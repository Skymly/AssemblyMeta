#requires -Version 7.0
[CmdletBinding()]
param([string] $Baseline, [switch] $Smoke, [switch] $Reverse)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$trees = [ordered]@{}
if ($Baseline) { $trees.A = (Resolve-Path -LiteralPath $Baseline).Path }
$trees.B = $root
$order = @($trees.Keys)
if ($Reverse) { [array]::Reverse($order) }
$out = Join-Path $root ('artifacts/B4build/' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
New-Item -ItemType Directory -Path $out -Force | Out-Null
Write-Host "Output: $out"
$cpu = if ($IsWindows) {
    Get-ItemPropertyValue 'HKLM:\HARDWARE\DESCRIPTION\System\CentralProcessor\0' -Name ProcessorNameString
} elseif ($IsMacOS) {
    sysctl -n machdep.cpu.brand_string
} else {
    (Select-String -Path /proc/cpuinfo -Pattern '^(model name|Hardware)\s*:' | Select-Object -First 1) -replace '^.*?:\s*\d+:.*?:\s*', ''
}
if (!$cpu) { $cpu = [Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString() }
$os = [Runtime.InteropServices.RuntimeInformation]::OSDescription
$bench = @('Program.cs','AssemblyMeta.Bench.csproj','run.ps1')
$hashes = foreach ($file in $bench) { (Get-FileHash "$PSScriptRoot/$file").Hash }
$sdk = $null
foreach ($label in $trees.Keys) {
    Push-Location $trees[$label]
    try {
        $actual = foreach ($file in $bench) { (Get-FileHash "eng/bench/$file").Hash }
        if (($actual -join ',') -ne ($hashes -join ',')) { throw 'Copy the same eng/bench files to both trees.' }
        $version = dotnet --version
        if ($LASTEXITCODE -or ($sdk -and $sdk -ne $version)) { throw 'SDK missing or different' }
        $sdk = $version
        dotnet build eng/bench/AssemblyMeta.Bench.csproj -c Release --artifacts-path "$out/$label" -v:q
        if ($LASTEXITCODE) { throw "Build failed: $label" }
    } finally { Pop-Location }
}

$cli = @()
if ($Smoke) { $cli += '--smoke' }
$runs = @{}
$report = @('# AssemblyMeta C# Release', '', "$os; $cpu; SDK $sdk; order: $order; smoke: $Smoke",
    '', 'RunGenerators only; medians in us and process-wide managed bytes (GC.GetTotalAllocatedBytes precise).', '')
foreach ($label in $order) {
    $json = dotnet "$out/$label/bin/AssemblyMeta.Bench/release/AssemblyMeta.Bench.dll" @cli
    if ($LASTEXITCODE) { throw "Benchmark failed: $label" }
    $run = $json | ConvertFrom-Json
    $run | Add-Member -NotePropertyMembers @{
        os = $os; cpu = "$cpu"; sdk = $sdk; root = $trees[$label]; order = $order; benchSHA256 = $hashes
        configuration = 'Release'; allocation = 'GC.GetTotalAllocatedBytes(precise:true), process delta'
    }
    $run | ConvertTo-Json -Depth 8 | Set-Content "$out/$label.json" -Encoding utf8
    $runs[$label] = $run
    $report += "## $label : $($trees[$label])"
    $report += "`n.NET $($run.runtime); Roslyn $($run.roslyn); processors $($run.processors); affinity $($run.affinity); seed $($run.seed); large $($run.size); incremental 32; warmup $($run.warmup); iterations $($run.iterations)`n"
    $report += '| Case | Step | Input chars | Source chars | us | bytes |'
    $report += '|---|---|---:|---:|---:|---:|'
    foreach ($row in $run.results) {
        $report += "| $($row.Name) | $($row.reason) | $($row.InputChars) | $($row.sourceChars) | $($row.medianUs) | $($row.medianBytes) |"
    }
    $report += ''
}
if ($Baseline) {
    foreach ($key in 'runtime','roslyn','processors','affinity','seed','size','warmup','iterations') {
        if ($runs.A.$key -ne $runs.B.$key) { throw "Mismatch: $key" }
    }
    $report += '## B relative to A (positive = more)'
    $report += "`n| Case | time % | bytes delta |"
    $report += '|---|---:|---:|'
    $diff = foreach ($b in $runs.B.results) {
        $a = $runs.A.results | Where-Object Name -eq $b.Name
        if ($a.reason -ne $b.reason -or $a.InputChars -ne $b.InputChars) { throw "Workload mismatch: $($b.Name)" }
        $pct = if ($a.medianUs -gt 0) { [math]::Round(100 * ($b.medianUs / $a.medianUs - 1), 2) } else { 'n/a' }
        $delta = $b.medianBytes - $a.medianBytes
        $report += "| $($b.Name) | $pct | $delta |"
        [pscustomobject]@{ Name = $b.Name; timePercent = $pct; bytesDelta = $delta }
    }
    $diff | ConvertTo-Json | Set-Content "$out/comparison.json" -Encoding utf8
}
$report | Set-Content "$out/results.md" -Encoding utf8
$report
