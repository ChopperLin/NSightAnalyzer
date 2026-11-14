param(
    [Parameter(Mandatory)] [string] $TracePath,
    [Parameter(Mandatory)] [string] $ViewerPath,
    [string] $CliPath,
    [int] $ExpectedContexts = 0,
    [int] $ExpectedSynchronizationEvents = 0,
    [switch] $RequireAllMatches,
    [switch] $IncludeSourceRoundtrip,
    [switch] $ScanAllSamples
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
if (-not $CliPath) { $CliPath = Join-Path $root 'src/NsightAnalyzer/bin/Release/net9.0-windows/nsight-analyzer.exe' }
$trace = (Get-Item -LiteralPath $TracePath).FullName
$viewer = (Get-Item -LiteralPath $ViewerPath).FullName
$workspace = Join-Path $root ('.local/verification/timeline-' + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $workspace -Force
$before = (Get-FileHash -LiteralPath $trace -Algorithm SHA256).Hash
function Invoke-TimelineCheck([string]$Operation, [string]$Name, [string[]]$Extra) {
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $raw = (& $CliPath $Operation $trace --viewer $viewer --workspace $workspace --timeout-ms 180000 @Extra) -join "`n"
    $exit = $LASTEXITCODE
    [IO.File]::WriteAllText((Join-Path $workspace ($Name + '.json')), $raw)
    $result = $raw | ConvertFrom-Json -Depth 100
    if ($exit -ne 0 -or -not $result.result.isSuccess) { throw "$Operation failed: $raw" }
    Write-Host "$Name $([Math]::Round($timer.Elapsed.TotalSeconds,2))s"
    return $result.result.value
}
try {
    $catalog = Invoke-TimelineCheck 'trace.timeline-metrics' 'catalog' @('--limit','10000')
    if ($catalog.metrics.truncated -or $catalog.metrics.totalCount -ne $catalog.metrics.items.Count) { throw 'Catalog did not close.' }
    $metric = @($catalog.metrics.items | Where-Object { $_.rowLabel -ceq '3D Engine Activity' -and $_.unit -eq 'percent' -and $_.rowOrdinal -eq 1 })
    if ($metric.Count -ne 1) { throw 'Fixture requires one exact 3D Engine Activity series.' }
    $samples = Invoke-TimelineCheck 'trace.timeline-samples' 'samples-first' @('--metric-key',$metric[0].key,'--limit','10000')
    if ($samples.samples.totalCount -ne $metric[0].sampleCount -or $samples.samples.returnedCount -eq 0) { throw 'Sample counts differ.' }
    if ($ScanAllSamples) {
        $page = $samples.samples
        $read = 0
        $previousTime = $null
        while ($true) {
            foreach ($sample in $page.items) {
                if ($sample.sourceOrdinal -ne $read -or ($null -ne $previousTime -and [long]$sample.timestampNs -le $previousTime)) { throw 'Sample continuity/order changed.' }
                $previousTime = [long]$sample.timestampNs
                $read++
            }
            if (-not $page.truncated) { break }
            if ($page.nextCursor -ne $read) { throw 'Sample continuation skipped data.' }
            $next = Invoke-TimelineCheck 'trace.timeline-samples' "samples-page-$read" @('--metric-key',$metric[0].key,'--cursor',"$read",'--limit','10000')
            if (($next.clock | ConvertTo-Json -Compress) -cne ($samples.clock | ConvertTo-Json -Compress) -or $next.samples.totalCount -ne $samples.samples.totalCount) { throw 'Sample snapshot changed.' }
            $page = $next.samples
        }
        if ($read -ne $samples.samples.totalCount) { throw 'Full sampling collection did not close.' }
    }
    $tailCursor = [Math]::Max(0, $samples.samples.totalCount - 3)
    $tail = Invoke-TimelineCheck 'trace.timeline-samples' 'samples-tail' @('--metric-key',$metric[0].key,'--cursor',"$tailCursor",'--limit','10')
    if ($tail.samples.truncated -or $tail.samples.returnedCount -ne 3 -or $tail.samples.items[0].sourceOrdinal -ne $tailCursor) { throw 'Tail pagination differs.' }
    $contexts = Invoke-TimelineCheck 'trace.context-intervals' 'contexts' @('--limit','10000')
    if ($contexts.intervals.truncated -or ($ExpectedContexts -gt 0 -and $contexts.intervals.totalCount -ne $ExpectedContexts)) { throw 'Context coverage differs.' }
    $sync = Invoke-TimelineCheck 'trace.queue-sync-events' 'sync' @('--limit','10000')
    if ($sync.events.truncated -or ($ExpectedSynchronizationEvents -gt 0 -and $sync.events.totalCount -ne $ExpectedSynchronizationEvents)) { throw 'Synchronization coverage differs.' }
    $matches = Invoke-TimelineCheck 'match-queue-sync' 'matches' @('--limit','500')
    $waitCount = @($sync.events.items | Where-Object kind -eq 'wait').Count
    if ($matches.waits.truncated -or $matches.waits.totalCount -ne $waitCount) { throw 'Wait join coverage differs.' }
    if ($RequireAllMatches -and @($matches.waits.items | Where-Object state -ne 'matched').Count -gt 0) { throw 'Fixture contains an unresolved or ambiguous wait.' }
    if ($IncludeSourceRoundtrip) {
        $null = Invoke-TimelineCheck 'trace.shader-source' 'source' @('--event-ordinal','1773','--shader-stage','Pixel',
            '--shader-hash','0xc7096045a5804ec3','--limit','10')
        $again = Invoke-TimelineCheck 'trace.timeline-samples' 'samples-after-source' @('--metric-key',$metric[0].key,'--limit','10000')
        if (($again.samples | ConvertTo-Json -Depth 30 -Compress) -cne ($samples.samples | ConvertTo-Json -Depth 30 -Compress)) { throw 'Source selection changed whole-trace samples.' }
    }
}
finally {
    $raw = (& $CliPath viewer-session.close $trace --viewer $viewer --workspace $workspace --timeout-ms 120000) -join "`n"
    [IO.File]::WriteAllText((Join-Path $workspace 'close.json'), $raw)
    if ($LASTEXITCODE -ne 0 -or -not ($raw | ConvertFrom-Json).result.isSuccess) { throw 'Timeline session did not close.' }
}
if ((Get-FileHash -LiteralPath $trace -Algorithm SHA256).Hash -cne $before) { throw 'Caller report changed.' }
$summary = [ordered]@{ status='passed'; viewer=$viewer; catalog=$catalog.metrics.totalCount; samples=$samples.samples.totalCount;
    contexts=$contexts.intervals.totalCount; synchronizationEvents=$sync.events.totalCount; waits=$matches.waits.totalCount;
    fullSampleScan=[bool]$ScanAllSamples; sourceRoundtrip=[bool]$IncludeSourceRoundtrip; evidence=$workspace } | ConvertTo-Json -Compress
[IO.File]::WriteAllText((Join-Path $workspace 'verification-summary.json'), $summary)
$summary
