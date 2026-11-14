param(
    [Parameter(Mandatory = $true)][string]$SingleFrameTrace,
    [Parameter(Mandatory = $true)][string]$ViewerPath,
    [string]$CliPath
)

# Real Ananta single-frame fixture gate. This composes atoms for verification;
# it is not a product wrapper and does not select a pass for a caller.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if (-not $CliPath) {
    $CliPath = Join-Path $repositoryRoot 'src/NsightAnalyzer/bin/Release/net9.0-windows/nsight-analyzer.exe'
}
$CliPath = (Resolve-Path -LiteralPath $CliPath).Path
$trace = (Resolve-Path -LiteralPath $SingleFrameTrace).Path
$viewer = (Resolve-Path -LiteralPath $ViewerPath).Path
$workspace = Join-Path $repositoryRoot ('.local/verification/instruction-context-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $workspace -Force | Out-Null
$inputHash = (Get-FileHash -LiteralPath $trace -Algorithm SHA256).Hash
$oracle = Get-Content -LiteralPath (Join-Path $repositoryRoot `
    'tests/NsightAnalyzer.Tests/Fixtures/range-instruction-vectors.json') -Raw | ConvertFrom-Json -Depth 100

function Invoke-Checked([string[]]$Arguments, [string]$Name) {
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $raw = (& $CliPath @Arguments --viewer $viewer --workspace $workspace --timeout-ms 120000) -join "`n"
    $exitCode = $LASTEXITCODE
    [IO.File]::WriteAllText((Join-Path $workspace ($Name + '.json')), $raw, [Text.UTF8Encoding]::new($false))
    $result = $raw | ConvertFrom-Json -Depth 100
    if ($exitCode -ne 0 -or -not $result.result.isSuccess) { throw "$Name failed: $raw" }
    Write-Host "$Name completed in $([Math]::Round($timer.Elapsed.TotalSeconds, 2))s"
    return $result
}

function Assert-Mix($Result, [int]$Ordinal) {
    $expected = @($oracle.ranges | Where-Object eventOrdinal -eq $Ordinal)
    if ($expected.Count -ne 1) { throw 'Missing unique historical oracle.' }
    $page = $Result.result.value.instructions
    if ($Result.result.value.scope.preorderOrdinal -ne $Ordinal -or
        $page.totalCount -ne $expected[0].rows.Count -or
        $page.returnedCount -ne $expected[0].rows.Count -or $page.truncated) {
        throw 'Wrong scope or incomplete Instruction Mix categories.'
    }
    $output = Get-ChildItem -LiteralPath (Join-Path $workspace '.local/runs') `
        -Recurse -Filter bridge-output.json -File | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
    $bridge = Get-Content -LiteralPath $output.FullName -Raw | ConvertFrom-Json -Depth 100
    if ($bridge.status -ne 'complete' -or -not $bridge.rangeInstructionTimelineMatches -or
        -not $bridge.rangeInstructionSelectionCleared -or -not $bridge.rangeInstructionInitialized -or
        $bridge.rangeInstructionSummaryCount -ne 1 -or -not $bridge.invokeSucceeded) {
        throw 'The final range context was not established.'
    }
    $models = @($bridge.models | Where-Object class -eq 'NV::ShaderProfiler::UI::InstructionMixModel')
    if ($models.Count -ne 1) { throw 'Instruction Mix model is missing or ambiguous.' }
    $rows = @($models[0].export.nodes | ForEach-Object {
        $cells = @{}
        foreach ($cell in $_.cells) { $cells[[int]$cell.column] = $cell.display }
        [pscustomobject][ordered]@{
            pipe = $cells[0]; family = $cells[1]; operation = $cells[2]
            sampleVector = $cells[3]; instructions = $cells[4]
        }
    } | Sort-Object pipe, family, operation)
    $expectedRows = @($expected[0].rows | Sort-Object pipe, family, operation)
    if (($rows | ConvertTo-Json -Depth 40 -Compress) -cne
        ($expectedRows | ConvertTo-Json -Depth 40 -Compress)) {
        throw 'A category or stall-vector value differs from the frozen oracle.'
    }
}

try {
    $a = Invoke-Checked @('trace.range-instruction-mix', $trace, '--event-ordinal', '1773', '--limit', '500') 'a-cold'
    Assert-Mix $a 1773
    $null = Invoke-Checked @('trace.shader-source', $trace, '--event-ordinal', '1773',
        '--shader-stage', 'Pixel', '--shader-hash', '0xc7096045a5804ec3', '--shader-occurrence', '0', '--limit', '1') 'source-selection'
    $b = Invoke-Checked @('trace.range-instruction-mix', $trace, '--event-ordinal', '3901', '--limit', '500') 'b-after-source'
    Assert-Mix $b 3901
    $again = Invoke-Checked @('trace.range-instruction-mix', $trace, '--event-ordinal', '1773', '--limit', '500') 'a-restored'
    Assert-Mix $again 1773
    if (($a.result.value.instructions.items | ConvertTo-Json -Depth 40 -Compress) -cne
        ($again.result.value.instructions.items | ConvertTo-Json -Depth 40 -Compress)) {
        throw 'Restored range differs from its cold snapshot.'
    }
}
finally { $null = Invoke-Checked @('viewer-session.close', $trace) 'close' }
if ((Get-FileHash -LiteralPath $trace -Algorithm SHA256).Hash -ne $inputHash) { throw 'Caller report changed.' }
[ordered]@{ status = 'passed'; viewer = $viewer; sequence = 'A/source/B/A'; evidence = $workspace } | ConvertTo-Json -Compress
