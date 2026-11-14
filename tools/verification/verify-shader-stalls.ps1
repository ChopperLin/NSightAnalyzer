param(
    [Parameter(Mandatory = $true)][string]$SingleFrameTrace,
    [Parameter(Mandatory = $true)][string]$ViewerPath,
    [string]$CliPath
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if (-not $CliPath) {
    $CliPath = Join-Path $repositoryRoot 'src/NsightAnalyzer/bin/Release/net9.0-windows/nsight-analyzer.exe'
}
$CliPath = (Resolve-Path -LiteralPath $CliPath).Path
$trace = (Resolve-Path -LiteralPath $SingleFrameTrace).Path
$viewer = (Resolve-Path -LiteralPath $ViewerPath).Path
$workspace = Join-Path $repositoryRoot ('.local/verification/shader-stalls-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $workspace -Force | Out-Null
$oracle = Get-Content -LiteralPath (Join-Path $repositoryRoot `
    'tests/NsightAnalyzer.Tests/Fixtures/shader-stall-layout.json') -Raw | ConvertFrom-Json -Depth 100
$inputHash = (Get-FileHash -LiteralPath $trace -Algorithm SHA256).Hash
function Invoke-Checked([string[]]$Arguments, [string]$Name) {
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $raw = (& $CliPath @Arguments --viewer $viewer --workspace $workspace --timeout-ms 120000) -join "`n"
    $exitCode = $LASTEXITCODE
    [IO.File]::WriteAllText((Join-Path $workspace ($Name + '.json')), $raw, [Text.UTF8Encoding]::new($false))
    $result = $raw | ConvertFrom-Json -Depth 100
    if ($exitCode -ne 0 -or -not $result.result.isSuccess) { throw "$Name failed: $raw" }
    if ($result.schemaVersion.major -ne 2 -or $result.schemaVersion.minor -lt 2) { throw 'Stall breakdown requires schema 2.2.' }
    Write-Host "$Name completed in $([Math]::Round($timer.Elapsed.TotalSeconds, 2))s"
    return $result
}
function Assert-Focus($Shader) {
    if ($Shader.key.stage -ne 'Pixel' -or $Shader.key.hash -ne '0xc7096045a5804ec3' -or
        $Shader.key.hashOccurrence -ne 0 -or $Shader.sampleCount -ne $oracle.focus.sampleCount -or
        $Shader.stallBreakdown.availability -ne 'available' -or $Shader.stallBreakdown.buckets.Count -ne 17) {
        throw 'Wrong ShaderKey, sample total or breakdown availability.'
    }
    for ($index = 0; $index -lt 17; $index++) {
        $bucket = $Shader.stallBreakdown.buckets[$index]
        if ($bucket.sourceOrdinal -ne $index -or $bucket.sampleCount -ne $oracle.focus.sampleVector[$index]) {
            throw "Stall bucket $index differs from the frozen independent-column oracle."
        }
    }
    if (($Shader.stallBreakdown.buckets | Measure-Object sampleCount -Sum).Sum -ne $Shader.sampleCount) {
        throw 'Full stall distribution does not close to the sample total.'
    }
}
try {
    $profile = Invoke-Checked @('trace.shader-profile', $trace, '--event-ordinal', '1773',
        '--shader-stage', 'Pixel', '--shader-hash', '0xc7096045a5804ec3', '--shader-occurrence', '0') 'profile'
    Assert-Focus $profile.result.value.shader
    $inventory = Invoke-Checked @('trace.range-shaders', $trace, '--event-ordinal', '1773',
        '--shader-hash', '0xc7096045a5804ec3', '--shader-occurrence', '0', '--limit', '20', '--detail') 'inventory-detail'
    $same = @($inventory.result.value.shaders.items | Where-Object { $_.key.stage -eq 'Pixel' -and $_.key.hashOccurrence -eq 0 })
    if ($same.Count -ne 1) { throw 'The focused shader is not unique in the detailed inventory.' }
    Assert-Focus $same[0]
    if (($same[0].stallBreakdown | ConvertTo-Json -Depth 20 -Compress) -cne
        ($profile.result.value.shader.stallBreakdown | ConvertTo-Json -Depth 20 -Compress)) { throw 'Profile and inventory disagree.' }
}
finally { $null = Invoke-Checked @('viewer-session.close', $trace) 'close' }
if ((Get-FileHash -LiteralPath $trace -Algorithm SHA256).Hash -ne $inputHash) { throw 'Caller report changed.' }
[ordered]@{status='passed';viewer=$viewer;bucketCount=17;sampleCount=3592;evidence=$workspace} | ConvertTo-Json -Compress
