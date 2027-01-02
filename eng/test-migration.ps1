param(
    [string]$WorkRoot = (Join-Path $PSScriptRoot '../artifacts'),
    [Alias('PackageDirectory', 'Feed')]
    [string]$PackageDir = (Join-Path $PSScriptRoot '../artifacts/packages'),
    [string]$VersionProps = (Join-Path $PSScriptRoot '../Directory.Build.props')
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$feed = (Resolve-Path -LiteralPath $PackageDir).ProviderPath
$props = [xml](Get-Content -Raw -LiteralPath $VersionProps)
$version = $props.Project.PropertyGroup.AssemblyMetaPackageVersion
if (!$version) { throw 'Missing AssemblyMetaPackageVersion' }

# Build a clean copy, without touching the sample's obj or the caller's NuGet cache.
$run = Join-Path $WorkRoot "migration/$([IO.Path]::GetRandomFileName())"
$cache = Join-Path $run 'packages'
$dir = Join-Path $run 'After'
New-Item -ItemType Directory -Path $dir | Out-Null
$props.Save((Join-Path $run 'Directory.Build.props'))
Get-ChildItem -LiteralPath (Join-Path $root 'samples/Migration/After') -File | Copy-Item -Destination $dir
$project = Join-Path $dir 'Migration.csproj'
$config = Join-Path $run 'NuGet.Config'
@"
<configuration>
  <packageSources><clear /><add key="local" value="$([Security.SecurityElement]::Escape($feed))" /></packageSources>
  <fallbackPackageFolders><clear /></fallbackPackageFolders>
</configuration>
"@ | Set-Content -LiteralPath $config
Write-Host "AssemblyMeta $version | feed: $feed | migration: $run"
# Prevent the SDK from appending its optional workload library-packs source.
$unused = Join-Path $run 'no-workloads'
dotnet restore $project --configfile $config --packages $cache --no-http-cache -p:Configuration=Release "-p:_WorkloadLibraryPacksFolder=$unused" -v:q
if ($LASTEXITCODE) { throw 'Migration restore failed' }

$assets = Get-Content -Raw -LiteralPath (Join-Path $dir 'obj/project.assets.json') | ConvertFrom-Json -AsHashtable
$ids = @('AssemblyMeta') + @('AssemblyInfo','Constants','Project','Metadata','Git','Resources','Strings' | ForEach-Object { "AssemblyMeta.$_" })
if (Compare-Object @($ids | ForEach-Object { "$_/$version" }) @($assets.libraries.Keys)) {
    throw "Unexpected packages: $($assets.libraries.Keys)"
}
foreach ($id in $ids) {
    $local = Join-Path $feed "$id.$version.nupkg"
    $restored = Join-Path $cache "$id/$version/$id.$version.nupkg".ToLowerInvariant()
    $origin = Get-Content -LiteralPath (Join-Path (Split-Path $restored) '.nupkg.metadata') -Raw | ConvertFrom-Json
    if ((Resolve-Path -LiteralPath $origin.source).ProviderPath -ne $feed) { throw "Unexpected source for $id" }
    if ((Get-FileHash -LiteralPath $local -Algorithm SHA256).Hash -ne (Get-FileHash -LiteralPath $restored -Algorithm SHA256).Hash) {
        throw "Migration package mismatch: $id"
    }
}
Write-Host 'Verified 8 local packages (SHA-256).'
dotnet build $project -c Release --no-restore -warnaserror -v:q
if ($LASTEXITCODE) { throw 'Migration build failed' }
$result = dotnet (Join-Path $dir 'bin/Release/net10.0/Migration.dll')
if ($LASTEXITCODE -or "$result" -cne 'PASS Migration: 7 modules | Hello Ada | Bonjour Ada') {
    throw "Migration assertions failed: $result"
}
Write-Host $result
