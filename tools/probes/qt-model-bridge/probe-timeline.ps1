[CmdletBinding(DefaultParameterSetName = 'Ordinal')]
param(
    [Parameter(Mandatory)] [string] $ReportPath,
    [Parameter(Mandatory)] [string] $ViewerPath,
    [Parameter(Mandatory)] [string] $OutputPath,
    [Parameter(Mandatory, ParameterSetName = 'Ordinal')] [ValidateRange(0, 1000000)] [int] $EventOrdinal,
    [Parameter(Mandatory, ParameterSetName = 'Path')] [string] $EventPath,
    [ValidateSet('objects', 'events', 'sync-context', 'samples')] [string] $Probe = 'samples',
    [ValidateRange(1, 256)] [int] $EventLimit = 8,
    [ValidateRange(1, 4096)] [int] $SampleLimit = 4096,
    [switch] $VerifyReadonlyCandidate,
    [ValidateRange(30, 600)] [int] $TimeoutSeconds = 180
)
$ErrorActionPreference = 'Stop'
$repository = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../..'))
$manifest = Get-Content -LiteralPath (Join-Path $repository '.local/build/qt-model-bridge/solidprobe.build.json') -Raw | ConvertFrom-Json
if ($manifest.timelineResearch -ne $true) {
    throw 'Build and install with -TimelineResearch first. Native research is absent from normal builds.'
}
$report = (Get-Item -LiteralPath $ReportPath).FullName
$output = [IO.Path]::GetFullPath($OutputPath)
$before = (Get-FileHash -LiteralPath $report -Algorithm SHA256).Hash
$settings = @{
    REQUIRE_METRIC_VIEWS = '0'; METRIC_CATALOG_ONLY = '1'
    ACTIVATE_PANEL = 'FlatTabPanel_Timeline'; ACTIVATE_PANEL_VIA_BUTTON = '1'
    PANEL_SETTLE_MIN_POLLS = '6'; OBJECT_LIFETIME_REGISTRY = '1'
    OBJECT_CLASS_MATCH = 'NV::UI::GridEventRow;NV::UI::GridRow;NV::UI::IGridAxisViewModel'
    OBJECT_MATCH_MODE = 'exact'; OBJECT_INCLUDE_INHERITED = '0'; OBJECT_INCLUDE_METHODS = '0'
}
if ($PSCmdlet.ParameterSetName -eq 'Path') { $settings.EVENT_PATH = $EventPath }
else { $settings.EVENT_ORDINAL = "$EventOrdinal" }
if ($Probe -ne 'objects') {
    $settings.TIMELINE_NATIVE_EVENTS = '1'
    $settings.TIMELINE_NATIVE_LIMIT = "$EventLimit"
}
if ($Probe -eq 'sync-context') { $settings.TIMELINE_NATIVE_FILTER = 'sync-context' }
if ($Probe -eq 'samples') {
    $settings.TIMELINE_NATIVE_DELEGATES = '1'
    $settings.TIMELINE_NATIVE_SAMPLES = '1'
    $settings.TIMELINE_VALIDATE_GRAPH = '1'
    $settings.TIMELINE_SAMPLE_LIMIT = "$SampleLimit"
}
if ($VerifyReadonlyCandidate) { $settings.TIMELINE_READONLY_VERIFY = '1' }
$runText = & (Join-Path $PSScriptRoot 'invoke_viewer_probe.ps1') `
    -ReportPath $report -OutputPath $output -Mode selection-metrics-export `
    -ViewerPath $ViewerPath -WindowMode hidden -VerifyWindowState `
    -Settings $settings -TimeoutSeconds $TimeoutSeconds
$run = $runText | ConvertFrom-Json
$after = (Get-FileHash -LiteralPath $report -Algorithm SHA256).Hash
$run | Add-Member -NotePropertyName reportSha256Before -NotePropertyValue $before
$run | Add-Member -NotePropertyName reportSha256After -NotePropertyValue $after
$run | Add-Member -NotePropertyName reportUnchanged -NotePropertyValue ($before -ceq $after)
$document = if (Test-Path -LiteralPath $output -PathType Leaf) {
    Get-Content -LiteralPath $output -Raw | ConvertFrom-Json
} else { $null }
$run | Add-Member -NotePropertyName researchStatus -NotePropertyValue $(
    if ($Probe -eq 'objects') { $document.objectRegistry.state }
    else { $document.nativeTimelineEvents.status })
$json = $run | ConvertTo-Json -Depth 10 -Compress
[IO.File]::WriteAllText([IO.Path]::ChangeExtension($output, '.run.json'), $json)
$json
if ($run.status -ne 'complete' -or $before -cne $after) { exit 1 }
if ($document.objectRegistry.state -ne 'active' -or $document.objectRegistry.overflow -ne 0) { exit 1 }
if ($Probe -ne 'objects' -and $document.nativeTimelineEvents.status -ne 'complete') { exit 1 }
