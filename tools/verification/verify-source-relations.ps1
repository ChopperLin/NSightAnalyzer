param(
    [Parameter(Mandatory=$true)][string]$SingleFrameTrace,
    [Parameter(Mandatory=$true)][string]$ViewerPath,
    [string]$CliPath
)
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$false
$root=(Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if (-not $CliPath) { $CliPath=Join-Path $root 'src/NsightAnalyzer/bin/Release/net9.0-windows/nsight-analyzer.exe' }
$CliPath=(Resolve-Path -LiteralPath $CliPath).Path
$trace=(Resolve-Path -LiteralPath $SingleFrameTrace).Path
$viewer=(Resolve-Path -LiteralPath $ViewerPath).Path
$workspace=Join-Path $root ('.local/verification/source-relations-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $workspace -Force | Out-Null
$inputHash=(Get-FileHash -LiteralPath $trace -Algorithm SHA256).Hash
function Invoke-Checked([int]$Line,[string]$Name) {
    $timer=[Diagnostics.Stopwatch]::StartNew()
    $raw=(& $CliPath trace.shader-source-relations $trace --event-ordinal 1773 --shader-stage Pixel `
        --shader-hash 0xc7096045a5804ec3 --source-line $Line --limit 100 --viewer $viewer --workspace $workspace --timeout-ms 120000) -join "`n"
    $exitCode=$LASTEXITCODE
    [IO.File]::WriteAllText((Join-Path $workspace ($Name+'.json')),$raw,[Text.UTF8Encoding]::new($false))
    $result=$raw | ConvertFrom-Json -Depth 100
    if ($exitCode -ne 0 -or -not $result.result.isSuccess) { throw "$Name failed: $raw" }
    $value=$result.result.value
    if ($value.scope.preorderOrdinal -ne 1773 -or $value.line -ne $Line -or $value.view -ne 'dxil' -or
        $value.shader.hash -ne '0xc7096045a5804ec3' -or $value.rows.truncated -or $value.sourceLocationsMode -ne 'allRequested') {
        throw 'Wrong or incomplete source relation scope.'
    }
    if ($Line -eq 252) {
        $locations=@($value.rows.items | Where-Object { $_.kind -eq 'inputDependency' -and $_.rowKind -eq 'location' } | Sort-Object relatedLine)
        if ($value.self.sampleCount -ne 969 -or $value.inputs.sampleCount -ne 1922 -or
            $value.inputs.instructionCount -ne 2 -or $value.outputs.availability -ne 'empty' -or
            $locations.Count -ne 2 -or $locations[0].relatedLine -ne 239 -or $locations[1].relatedLine -ne 244 -or
            @($locations | Where-Object sampleCount -ne 961).Count -gt 0) { throw 'Line 252 producer oracle differs.' }
    } else {
        $locations=@($value.rows.items | Where-Object { $_.kind -eq 'outputStallLocation' -and $_.rowKind -eq 'location' } | Sort-Object relatedLine)
        if ($value.self.sampleCount -ne 15 -or $value.inputs.availability -ne 'empty' -or
            $value.outputs.sampleCount -ne 965 -or $value.outputs.instructionCount -ne 2 -or
            (($locations.relatedLine -join ',') -ne '244,252,271')) { throw 'Line 239 consumer oracle differs.' }
    }
    Write-Host "$Name completed in $([Math]::Round($timer.Elapsed.TotalSeconds,2))s"
    return $value
}
try {
    $a=Invoke-Checked 252 'line252-cold'
    $null=Invoke-Checked 239 'line239'
    $again=Invoke-Checked 252 'line252-restored'
    if (($a.rows.items | ConvertTo-Json -Depth 40 -Compress) -cne ($again.rows.items | ConvertTo-Json -Depth 40 -Compress)) {
        throw 'Source relation A/B/A closure failed.'
    }
}
finally {
    $raw=(& $CliPath viewer-session.close $trace --viewer $viewer --workspace $workspace --timeout-ms 120000) -join "`n"
    [IO.File]::WriteAllText((Join-Path $workspace 'close.json'),$raw)
    if ($LASTEXITCODE -ne 0 -or -not ($raw | ConvertFrom-Json).result.isSuccess) { throw 'Session did not close.' }
}
if ((Get-FileHash -LiteralPath $trace -Algorithm SHA256).Hash -ne $inputHash) { throw 'Caller report changed.' }
[ordered]@{status='passed';viewer=$viewer;sequence='252/239/252';evidence=$workspace} | ConvertTo-Json -Compress
