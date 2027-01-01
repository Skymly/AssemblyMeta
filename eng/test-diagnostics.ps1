#requires -Version 7.0
param([Parameter(Mandatory)][string]$Feed, [Parameter(Mandatory)][string]$WorkRoot)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$version = ([xml](Get-Content "$PSScriptRoot/../Directory.Build.props" -Raw)).Project.PropertyGroup.AssemblyMetaPackageVersion
$dir = (New-Item -ItemType Directory "$WorkRoot/diagnostics-$([IO.Path]::GetRandomFileName())").FullName
$escaped = [Security.SecurityElement]::Escape((Resolve-Path -LiteralPath $Feed).ProviderPath)
"<configuration><packageSources><clear/><add key='local' value='$escaped'/></packageSources><fallbackPackageFolders><clear/></fallbackPackageFolders></configuration>" |
    Set-Content "$dir/NuGet.Config"
'<Project />' | Set-Content "$dir/Directory.Build.props"
foreach ($lang in 'vb','cs') {
    $project = New-Item -ItemType Directory "$dir/$lang"
    "<root>`n  <data name='___'><value>ignored</value></data></root>" | Set-Content "$project/Strings.resx"
    @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><EnableDefaultCompileItems>false</EnableDefaultCompileItems><EnableDefaultEmbeddedResourceItems>false</EnableDefaultEmbeddedResourceItems><TargetFramework>net10.0</TargetFramework><RestorePackagesPath>$dir/cache</RestorePackagesPath></PropertyGroup>
  <ItemGroup><EmbeddedResource Include="Strings.resx" /><PackageReference Include="AssemblyMeta.Strings" Version="[$version]" /></ItemGroup>
</Project>
"@ | Set-Content "$project/BadKey.$($lang)proj"
    foreach ($severity in 'warning','error') {
        $flags = @(if ($severity -eq 'error') { '-p:WarningsAsErrors=AM0010' })
        $log = "$dir/$lang-$severity.log"
        dotnet build $project -c Release -t:Rebuild @flags *> $log
        $code = $LASTEXITCODE
        Get-Content $log | Write-Host
        if (($code -eq 0) -ne ($severity -eq 'warning') -or
            !(Select-String -LiteralPath $log -Pattern 'AM0010.*___') -or
            !(Select-String -LiteralPath $log -Pattern 'Strings\.resx(\(2[,)]|.*___)')) {
            throw "$lang AM0010 $severity missing or incorrect exit $code"
        }
        Write-Host "PASS $lang AM0010 $severity exit=$code"
    }
}
$constants = (1..25000 | ForEach-Object { "<Constant Include='K$_' Value='x'/>" }) -join "`n"
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><EnableDefaultCompileItems>false</EnableDefaultCompileItems><EnableDefaultEmbeddedResourceItems>false</EnableDefaultEmbeddedResourceItems><TargetFramework>net10.0</TargetFramework><RestorePackagesPath>$dir/cache</RestorePackagesPath></PropertyGroup>
  <ItemGroup><PackageReference Include="AssemblyMeta.Constants" Version="[$version]" />$constants</ItemGroup>
</Project>
"@ | Set-Content "$dir/TooLarge.csproj"
dotnet build "$dir/TooLarge.csproj" -c Release *> "$dir/size.log"
$exitCode = $LASTEXITCODE
Get-Content "$dir/size.log" | Write-Host
if (!$exitCode -or !(Select-String -LiteralPath "$dir/size.log" -Pattern 'AM0014.*100003.*100000.*25000')) {
    throw 'Expected the encoding task to report the field limit and item count'
}
Write-Host 'PASS AM0014 oversized payload rejected by task'
