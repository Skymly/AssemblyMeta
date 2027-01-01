#requires -Version 7.0
param([ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$RunName = "verify-$([guid]::NewGuid().ToString('N'))")

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$root = Split-Path -Parent $PSScriptRoot
$run = (New-Item -ItemType Directory -Path "$root/artifacts/$RunName").FullName
$feed = (New-Item -ItemType Directory -Path "$run/artifacts/packages").FullName
$version = ([xml](Get-Content "$root/Directory.Build.props" -Raw)).Project.PropertyGroup.AssemblyMetaPackageVersion
$consumerCache = Join-Path $run 'consumer-cache'
# Match the heading consumed by release.yml before the layout test can pack anything.
$headings = @(Get-Content -LiteralPath "$root/CHANGELOG.md" | Where-Object { $_ -ceq "## $version" })
if ($headings.Count -ne 1) { throw "CHANGELOG.md 必须有且仅有一个精确标题 ## $version" }

function Assert-LocalPackage([string]$id, [string]$cache) {
    $folder = Join-Path $cache "$($id.ToLowerInvariant())/$version"
    $metadata = Get-Content "$folder/.nupkg.metadata" -Raw | ConvertFrom-Json
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath "$feed/$id.$version.nupkg").Hash
    $cached = (Get-FileHash -Algorithm SHA256 -LiteralPath "$folder/$($id.ToLowerInvariant()).$version.nupkg").Hash
    if ($hash -ne $cached -or (Resolve-Path -LiteralPath $metadata.source).Path -ne $feed) {
        throw "$id $version 包源或 SHA-256 不匹配"
    }
    Write-Host "$id $version $hash $($metadata.source)"
    [pscustomobject]@{Id=$id;Version=$version;Source=$metadata.source;SHA256=$hash;Cache=$cache} |
        Export-Csv -Path "$run/packages.csv" -Append
}

function Test-MissingDependency {
    $negative = Join-Path $run 'missing'
    $partial = New-Item -ItemType Directory "$negative/artifacts/packages"
    Get-ChildItem $feed -Filter '*.nupkg' | Where-Object Name -NotLike 'AssemblyMeta.Strings.*' |
        Copy-Item -Destination $partial
    New-Item -ItemType Directory "$negative/samples" | Out-Null
    Copy-Item "$root/samples/nuget.config" "$negative/samples"
    Copy-Item "$root/samples/AssemblyMeta.Sample/AssemblyMeta.Sample.csproj" "$negative/samples"
    dotnet restore "$negative/samples/AssemblyMeta.Sample.csproj" --packages "$negative/cache" *> "$negative/restore.log"
    if (!$LASTEXITCODE -or !(Select-String -Path "$negative/restore.log" -Pattern 'NU110[01].*AssemblyMeta\.Strings')) {
        throw "应拒绝缺少 Strings 的源。见 $negative/restore.log"
    }
}

function Invoke-Sample([string]$name, [string]$mode, [string[]]$properties = @()) {
    $project = "./samples/$name"
    Write-Host "== $name $mode $properties =="
    dotnet build $project -c Release @properties
    if ($LASTEXITCODE) { throw "$name 编译失败" }
    $arguments = if ($mode) { @('--', $mode) } else { @() }
    dotnet run --project $project -c Release --no-build @arguments
    if ($LASTEXITCODE) { throw "$name $mode 断言失败" }
}

$previous = @{}
foreach ($key in 'NUGET_PACKAGES','NUGET_HTTP_CACHE_PATH','ASSEMBLYMETA_VERIFIED_FEED','DOTNET_CLI_HOME','RestoreSources') {
    $previous[$key] = [Environment]::GetEnvironmentVariable($key)
}
Push-Location $root
try {
    Write-Host "验证目录 $run"
    $env:NUGET_PACKAGES = Join-Path $run 'build-cache'
    $env:NUGET_HTTP_CACHE_PATH = Join-Path $run 'http'
    $env:DOTNET_CLI_HOME = Join-Path $run 'cli'
    $env:ASSEMBLYMETA_VERIFIED_FEED = $feed
    # Finish the outer build before the layout test starts its own dotnet pack.
    dotnet build ./AssemblyMeta.slnx -c Release -nr:false
    if ($LASTEXITCODE) { throw '解决方案构建失败' }
    dotnet test ./AssemblyMeta.slnx -c Release --no-build --logger trx --results-directory "$run/results"
    if ($LASTEXITCODE -or @(Get-ChildItem $feed -Filter '*.nupkg').Count -ne 8) { throw '测试或八包布局检查失败' }

    # A repository restore override must never override the consumer source mapping.
    $env:RestoreSources = $null
    & "$PSScriptRoot/test-consumers.ps1" -PackageDir $feed -WorkRoot $run

    & "$PSScriptRoot/test-trademark.ps1" -PackageDir $feed -WorkRoot $run
    & "$PSScriptRoot/test-migration.ps1" -PackageDir $feed -WorkRoot $run

    # Keep the sample tree inside the checkout (Git sample), with its own obj and file-app path.
    Get-ChildItem ./samples -Recurse -File | ForEach-Object {
        $relative = [IO.Path]::GetRelativePath($root, $_.FullName)
        if ($relative -notmatch '[/\\](bin|obj)[/\\]') {
            $target = Join-Path $run $relative
            [void][IO.Directory]::CreateDirectory((Split-Path $target))
            Copy-Item -LiteralPath $_.FullName -Destination $target
        }
    }
    Set-Location $run
    $env:NUGET_PACKAGES = $consumerCache
    Invoke-Sample AssemblyMeta.Sample
    Invoke-Sample AssemblyInfoOnly
    Invoke-Sample AssemblyInfoOnly -properties '-p:GenerateAssemblyInfo=false'
    Invoke-Sample Git real
    $previousGitHubRef = $env:GITHUB_REF
    try {
        $env:GITHUB_REF = 'refs/pull/15/merge'
        Invoke-Sample Git pr
    }
    finally {
        $env:GITHUB_REF = $previousGitHubRef
    }
    Invoke-Sample Git nourl '-p:PublishRepositoryUrl=false'
    Invoke-Sample Git pending '-p:DesignTimeBuild=true'

    Write-Host '== file-based ProjectProperty =='
    $env:NUGET_PACKAGES = Join-Path $run 'file-cache'
    dotnet run --file ./samples/file-app/App.cs
    if ($LASTEXITCODE) { throw '样例失败' }

    Assert-LocalPackage 'AssemblyMeta.Project' $env:NUGET_PACKAGES
    $env:NUGET_PACKAGES = $consumerCache

    Invoke-Sample Resources
    Invoke-Sample Strings
    Invoke-Sample VisualBasic

    foreach ($id in 'AssemblyMeta','AssemblyMeta.AssemblyInfo','AssemblyMeta.Constants','AssemblyMeta.Project',
                     'AssemblyMeta.Metadata','AssemblyMeta.Git','AssemblyMeta.Resources','AssemblyMeta.Strings') {
        Assert-LocalPackage $id $consumerCache
    }
    Test-MissingDependency
    & "$PSScriptRoot/test-boundaries.ps1" -Feed $feed -WorkRoot $run
    & "$PSScriptRoot/test-diagnostics.ps1" -Feed $feed -WorkRoot $run
    & "$PSScriptRoot/test-docs.ps1" -Directory "$run/samples/docs"
    Set-Location $root
    $env:NUGET_PACKAGES = Join-Path $run 'build-cache'
    $env:RestoreSources = $previous['RestoreSources']
    $toolArgs = @()
    if ($env:ASSEMBLYMETA_TOOL_CONFIG) { $toolArgs = @('--configfile', $env:ASSEMBLYMETA_TOOL_CONFIG) }
    dotnet tool restore @toolArgs
    if ($LASTEXITCODE) { throw 'DocFX 还原失败' }
    dotnet docfx ./docs/docfx.json --output "$run/docs" --warningsAsErrors
    if ($LASTEXITCODE -or !(Test-Path "$run/docs/index.html")) { throw 'DocFX 构建失败' }
    $mention = Get-ChildItem "$run/docs" -Recurse -File | Select-String 'AssemblyMeta.Resources' -SimpleMatch -List |
        Select-Object -First 1
    if (!$mention) { throw '文档站产物里没有 AssemblyMeta.Resources' }
    Write-Host "验证通过。包目录 $feed"
}
finally {
    Pop-Location
    foreach ($key in $previous.Keys) { [Environment]::SetEnvironmentVariable($key, $previous[$key]) }
}
