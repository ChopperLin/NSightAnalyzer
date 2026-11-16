[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $ReportPath,

    [Parameter(Mandatory = $true)]
    [string] $OutputPath,

    [Parameter(Mandatory = $true)]
    [ValidateSet(
        'heartbeat',
        'trace-metadata',
        'timeline-metrics', 'timeline-samples', 'timeline-contexts', 'timeline-sync',
        'event-discovery',
        'event-export',
        'metrics-discovery',
        'metrics-export',
        'model-catalog',
        'model-export',
        'object-catalog',
        'capture-offline-discovery',
        'capture-event-outline',
        'capture-event-parameters',
        'capture-event-facts',
        'capture-object-details',
        'capture-live-preflight',
        'capture-live-discovery',
        'capture-debugger-live-preflight',
        'capture-debugger-live-discovery',
        'capture-live-target-export',
        'capture-live-target-pixel',
        'selection-metrics-export')]
    [string] $Mode,

    [hashtable] $Settings = @{},

    [ValidateRange(5, 600)]
    [int] $TimeoutSeconds = 120,

    [ValidateSet('hidden', 'visible')]
    [string] $WindowMode = 'hidden',

    [switch] $VerifyWindowState,

    [string] $ViewerPath = 'C:\Program Files\NVIDIA Corporation\Nsight Graphics 2026.2.0\host\windows-desktop-nomad-x64\ngfx-ui.exe'
)

$ErrorActionPreference = 'Stop'
$verifiedVersion = 'unresolved'
$verifiedBuild = 'unresolved'
$runStarted = Get-Date
$timer = [System.Diagnostics.Stopwatch]::StartNew()
$requestId = [Guid]::NewGuid().ToString('N')
$crashReporterCount = 0
$viewerExitCode = $null
$probeDocument = $null
$reportIdentity = $null
$resolvedOutput = $null
$windowObservation = [ordered]@{
    enabled = [bool]$VerifyWindowState
    intervalMs = 25
    sampleCount = 0
    maximumTopLevelWindows = 0
    maximumPerceivableWindows = 0
    foregroundSamples = 0
}
$viewerHostTable = Join-Path $PSScriptRoot `
    '..\..\..\src\NsightAnalyzer\Adapters\NsightViewer2026_2\viewer-host-targets.json'
$verifiedTargets = @(Get-Content -LiteralPath $viewerHostTable -Raw | ConvertFrom-Json)

function Write-RunResult {
    param(
        [Parameter(Mandatory = $true)]
        [string] $Status,

        [string] $ErrorCode,

        [string] $Message
    )

    $timer.Stop()
    [ordered]@{
        schema = 'NsightSolidProbeRunV1'
        status = $Status
        errorCode = $ErrorCode
        message = $Message
        requestId = $requestId
        reportId = $reportIdentity
        mode = $Mode
        windowMode = $WindowMode
        viewerVersion = $verifiedVersion
        viewerBuild = $verifiedBuild
        viewerExitCode = $viewerExitCode
        durationMs = [Math]::Round($timer.Elapsed.TotalMilliseconds)
        crashReporterCount = $crashReporterCount
        outputPath = $resolvedOutput
        outputSchema = if ($null -ne $probeDocument) { $probeDocument.schema } else { $null }
        outputStatus = if ($null -ne $probeDocument) { $probeDocument.status } else { $null }
        bridgeVersion = if ($null -ne $probeDocument) { $probeDocument.pluginVersion } else { $null }
        windowObservation = $windowObservation
        outputStage = if ($null -ne $probeDocument) { $probeDocument.stage } else { $null }
    } | ConvertTo-Json -Compress -Depth 8
}

try {
    $report = Get-Item -LiteralPath $ReportPath
    $supportedExtensions = @('.ngfx-gputrace', '.ngfx-capture', '.ngfx-cap')
    if ($report.PSIsContainer -or $supportedExtensions -notcontains $report.Extension.ToLowerInvariant()) {
        throw 'ReportPath must name an existing .ngfx-gputrace, .ngfx-capture, or .ngfx-cap file.'
    }

    $viewer = Get-Item -LiteralPath $ViewerPath
    $viewerVersion = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($viewer.FullName)
    $candidateTargets = @($verifiedTargets | Where-Object {
            $_.fileProductVersion -ceq $viewerVersion.ProductVersion
        })
    if ($candidateTargets.Count -eq 0) {
        throw "The probe has no verified entry for Viewer product version '$($viewerVersion.ProductVersion)'."
    }

    $pluginPath = Join-Path $viewer.DirectoryName 'Plugins\generic\solidprobe.dll'
    if (-not (Test-Path -LiteralPath $pluginPath -PathType Leaf)) {
        throw 'The version-pinned SolidProbe plugin hook is not installed.'
    }
    # A pre-0.56 bridge ignores window concealment outside sessions. Reject
    # stale/mismatched bytes before launch rather than discovering that after
    # a visible Viewer has already interrupted the user.
    $pluginSource = Join-Path $PSScriptRoot 'solid_probe_plugin.cpp'
    $sourceVersion = [regex]::Match((Get-Content -LiteralPath $pluginSource -Raw),
        'kPluginVersion\s*=\s*"([^"]+)"')
    $buildManifestPath = Join-Path $PSScriptRoot `
        '..\..\..\.local\build\qt-model-bridge\solidprobe.build.json'
    if (-not (Test-Path -LiteralPath $buildManifestPath -PathType Leaf)) {
        throw 'Build the current bridge before probing; its verified build manifest is missing.'
    }
    $buildManifest = Get-Content -LiteralPath $buildManifestPath -Raw | ConvertFrom-Json
    if ($buildManifest.decodedTimelineSha256 -cne
        (Get-FileHash -LiteralPath (Join-Path $PSScriptRoot '../../../src/NsightAnalyzer/Adapters/NsightViewer2026_2/Bridge/DecodedTimelineReader.h') -Algorithm SHA256).Hash) {
        throw 'Build and install the changed Timeline candidate before probing.'
    }
    if (-not $sourceVersion.Success -or $buildManifest.schema -cne 'NsightSolidProbeBuildV1' -or
        $buildManifest.bridgeVersion -cne $sourceVersion.Groups[1].Value -or
        $buildManifest.sourceSha256 -cne (Get-FileHash -LiteralPath $pluginSource -Algorithm SHA256).Hash -or
        $buildManifest.binarySha256 -cne (Get-FileHash -LiteralPath $pluginPath -Algorithm SHA256).Hash) {
        throw 'Build and install the current bridge into this Viewer before probing; source/build/installed hashes differ.'
    }

    $resolvedOutput = [System.IO.Path]::GetFullPath($OutputPath)
    $outputDirectory = Split-Path -Parent $resolvedOutput
    if (-not (Test-Path -LiteralPath $outputDirectory -PathType Container)) {
        $null = New-Item -ItemType Directory -Path $outputDirectory -Force
    }

    $reportIdentity = '{0}:{1}:{2}' -f @(
        $report.Name,
        $report.Length,
        $report.LastWriteTimeUtc.Ticks)

    $reservedSettings = @(
        'OUTPUT',
        'MODE',
        'REQUEST_ID',
        'REPORT_ID',
        'WINDOW_MODE',
        'QUIT_WHEN_READY',
        'QUIT_AFTER_HEARTBEAT')

    $startInfo = [System.Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = $viewer.FullName
    $startInfo.WorkingDirectory = $viewer.DirectoryName
    $startInfo.UseShellExecute = $false
    $startInfo.ArgumentList.Add($report.FullName)
    $startInfo.ArgumentList.Add('-plugin')
    $startInfo.ArgumentList.Add('SolidProbe')
    $startInfo.Environment['NSIGHT_SOLID_PROBE_OUTPUT'] = $resolvedOutput
    $startInfo.Environment['NSIGHT_SOLID_PROBE_MODE'] = $Mode
    $startInfo.Environment['NSIGHT_SOLID_PROBE_WINDOW_MODE'] = $WindowMode
    $startInfo.Environment['NSIGHT_SOLID_PROBE_REQUEST_ID'] = $requestId
    $startInfo.Environment['NSIGHT_SOLID_PROBE_REPORT_ID'] = $reportIdentity
    $bridgeTargets = @($candidateTargets | ForEach-Object {
        [ordered]@{
            applicationVersion = $_.productVersion + ' (build ' + $_.productBuild + ') (' + $_.productSku + ')'
            qtRuntimeVersion = $_.qtRuntimeVersion
            qtCompileVersion = $_.qtCompileVersion
            nsightVersion = $_.nsightVersion
            nsightBuild = $_.productBuild
            compatibilityProfile = $_.compatibilityProfile
        }
    })
    $startInfo.Environment['NSIGHT_SOLID_PROBE_VERIFIED_HOST_TARGETS'] =
        ($bridgeTargets | ConvertTo-Json -Compress -AsArray)
    if ($Mode -eq 'heartbeat') {
        $startInfo.Environment['NSIGHT_SOLID_PROBE_QUIT_AFTER_HEARTBEAT'] = '1'
    } else {
        $startInfo.Environment['NSIGHT_SOLID_PROBE_QUIT_WHEN_READY'] = '1'
    }

    foreach ($entry in $Settings.GetEnumerator()) {
        $key = $entry.Key.ToString().Trim().ToUpperInvariant()
        if ($key -notmatch '^[A-Z0-9_]+$' -or $reservedSettings -contains $key) {
            throw "Invalid or reserved probe setting: $key"
        }
        $startInfo.Environment["NSIGHT_SOLID_PROBE_$key"] = $entry.Value.ToString()
    }

    if ($VerifyWindowState -and -not ('NsightAnalyzer.Probes.ProbeWindowObserver' -as [type])) {
        Add-Type -Path (Join-Path $PSScriptRoot 'ProbeWindowObserver.cs')
    }
    $process = [System.Diagnostics.Process]::Start($startInfo)
    if ($null -eq $process) {
        throw 'Nsight Viewer did not start.'
    }
    $viewerProcessId = $process.Id

    $processTimer = [Diagnostics.Stopwatch]::StartNew()
    if ($VerifyWindowState) {
        do {
            $observed = [NsightAnalyzer.Probes.ProbeWindowObserver]::Sample($viewerProcessId)
            $windowObservation.sampleCount++
            $windowObservation.maximumTopLevelWindows = [Math]::Max(
                $windowObservation.maximumTopLevelWindows, $observed.TopLevelWindows)
            $windowObservation.maximumPerceivableWindows = [Math]::Max(
                $windowObservation.maximumPerceivableWindows, $observed.PerceivableWindows)
            if ($observed.OwnsForeground) { $windowObservation.foregroundSamples++ }
            $finished = $process.WaitForExit($windowObservation.intervalMs)
        } while (-not $finished -and $processTimer.Elapsed.TotalSeconds -lt $TimeoutSeconds)
    }
    else {
        $finished = $process.WaitForExit($TimeoutSeconds * 1000)
    }
    if (-not $finished) {
        $process.Kill($true)
        $process.WaitForExit()
        $viewerExitCode = $process.ExitCode
        throw "Nsight Viewer exceeded the ${TimeoutSeconds}s timeout."
    }
    $viewerExitCode = $process.ExitCode

    Start-Sleep -Milliseconds 500
    $expectedCrashReporter = Join-Path $viewer.DirectoryName 'CrashReporter.exe'
    $newCrashReporters = @(
        Get-CimInstance Win32_Process -Filter "Name = 'CrashReporter.exe'" |
            Where-Object {
                $_.ParentProcessId -eq $viewerProcessId -and
                    $_.ExecutablePath -eq $expectedCrashReporter
            } |
            ForEach-Object {
                Get-Process -Id $_.ProcessId -ErrorAction SilentlyContinue
            })
    $crashReporterCount = $newCrashReporters.Count
    foreach ($crashReporter in $newCrashReporters) {
        $null = $crashReporter.CloseMainWindow()
        if (-not $crashReporter.WaitForExit(500)) {
            $crashReporter.Kill()
            $crashReporter.WaitForExit()
        }
    }

    if ($viewerExitCode -ne 0) {
        throw "Nsight Viewer exited with code $viewerExitCode."
    }
    if ($crashReporterCount -gt 0) {
        throw 'Nsight Viewer spawned CrashReporter during this probe run.'
    }
    if ($VerifyWindowState -and ($windowObservation.foregroundSamples -gt 0 -or
        ($WindowMode -eq 'hidden' -and $windowObservation.maximumPerceivableWindows -gt 0))) {
        throw 'The Viewer exposed a perceivable window or took foreground during this probe run.'
    }
    if (-not (Test-Path -LiteralPath $resolvedOutput -PathType Leaf)) {
        throw 'The expected probe output was not written.'
    }

    $outputItem = Get-Item -LiteralPath $resolvedOutput
    if ($outputItem.LastWriteTime -lt $runStarted) {
        throw 'The probe output is stale.'
    }
    $probeDocument = Get-Content -LiteralPath $resolvedOutput -Raw | ConvertFrom-Json
    if ($probeDocument.requestId -ne $requestId) {
        throw 'The probe output requestId does not match this run.'
    }
    if ($probeDocument.reportId -cne $reportIdentity) {
        throw 'The probe output reportId does not match this run.'
    }
    if ($probeDocument.mode -cne $Mode -or $probeDocument.windowMode -cne $WindowMode) {
        throw 'The probe did not establish the requested operation and window mode.'
    }
    if (-not $sourceVersion.Success -or
        $probeDocument.pluginVersion -cne $sourceVersion.Groups[1].Value) {
        throw 'The installed probe bridge does not match the committed source version.'
    }
    if ([string]::IsNullOrWhiteSpace($probeDocument.schema)) {
        throw 'The probe output has no schema.'
    }
    $verifiedTarget = $candidateTargets | Where-Object {
        ($_.productVersion + ' (build ' + $_.productBuild + ') (' + $_.productSku + ')') -ceq
            $probeDocument.applicationVersion -and
        $_.qtRuntimeVersion -ceq $probeDocument.qtRuntimeVersion -and
        $_.qtCompileVersion -ceq $probeDocument.qtCompileVersion -and
        $_.nsightVersion -ceq $probeDocument.verifiedHostTarget.nsightVersion -and
        $_.productBuild -ceq $probeDocument.verifiedHostTarget.nsightBuild -and
        $_.compatibilityProfile -ceq $probeDocument.verifiedHostTarget.compatibilityProfile
    } | Select-Object -First 1
    if (-not $verifiedTarget) {
        throw 'The decoding Viewer version/build does not match the probe target.'
    }
    $verifiedVersion = $verifiedTarget.productVersion
    $verifiedBuild = $verifiedTarget.productBuild
    if ($probeDocument.status -in @('error', 'timeout')) {
        Write-RunResult -Status 'error' -ErrorCode "probe.$($probeDocument.stage)" `
            -Message 'The probe returned a structured error.'
        exit 2
    }

    Write-RunResult -Status 'complete'
    exit 0
} catch {
    Write-RunResult -Status 'error' -ErrorCode 'probe.run_failed' -Message $_.Exception.Message
    exit 1
}
