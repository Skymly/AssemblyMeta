param(
    [string]$WorkRoot = (Join-Path $PSScriptRoot '../artifacts'),
    [Alias('PackageDirectory', 'Feed')]
    [string]$PackageDir = (Join-Path $PSScriptRoot '../artifacts/packages')
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$feed = (Resolve-Path -LiteralPath $PackageDir).ProviderPath
$props = [xml](Get-Content -LiteralPath (Join-Path $root 'Directory.Build.props') -Raw)
$version = $props.Project.PropertyGroup.AssemblyMetaPackageVersion
if (!$version) { throw 'Missing AssemblyMetaPackageVersion' }
$id = 'AssemblyMeta.AssemblyInfo'
$package = Join-Path $feed "$id.$version.nupkg"
$hash = (Get-FileHash -LiteralPath $package).Hash
$run = Join-Path $WorkRoot "trademark/$([IO.Path]::GetRandomFileName())"
New-Item -ItemType Directory -Path $run | Out-Null
Write-Host "Testing $package ($hash) in $run"
foreach ($file in 'Directory.Build.props', 'Directory.Build.targets', 'Directory.Packages.props') {
    Set-Content -LiteralPath (Join-Path $run $file) -Value '<Project />'
}
$config = Join-Path $run 'NuGet.Config'
@"
<configuration>
  <packageSources><clear /><add key="local" value="$([Security.SecurityElement]::Escape($feed))" /></packageSources>
  <fallbackPackageFolders><clear /></fallbackPackageFolders>
</configuration>
"@ | Set-Content -LiteralPath $config

$cases = @(
    @{ Name = 'default'; Props = '<Trademark>Hidden</Trademark>'; Expected = '9:absent' }
    @{ Name = 'off'; Props = '<AssemblyMetaIncludeTrademark>false</AssemblyMetaIncludeTrademark><Trademark>Hidden</Trademark>'; Expected = '9:absent' }
    @{ Name = 'on'; Props = '<Trademark>First</Trademark><Trademark>Sky™ &quot;B&quot; #;\</Trademark>'; Expected = '10:Sky™ "B" #;\' }
    @{ Name = 'missing'; Props = ''; Expected = '10:' }
    @{ Name = 'empty'; Props = '<Trademark>First</Trademark><Trademark />'; Expected = '10:' }
    @{ Name = 'no-sdk'; Props = '<GenerateAssemblyInfo>false</GenerateAssemblyInfo><Trademark>Independent</Trademark>'; Expected = '10:Independent' }
    @{ Name = 'manual'; Props = '<GenerateAssemblyTrademarkAttribute>false</GenerateAssemblyTrademarkAttribute><Trademark>Property</Trademark>'; Expected = '10:Property' }
)
foreach ($lang in 'cs', 'vb') {
    foreach ($case in $cases) {
        $name = "$lang-$($case.Name)"
        $dir = Join-Path $run $name
        $cache = Join-Path $run "packages/$name"
        $project = Join-Path $dir "Consumer.${lang}proj"
        New-Item -ItemType Directory -Path $dir | Out-Null
        $enabled = $case.Name -notin 'default', 'off'
        $optIn = if ($enabled) { '<AssemblyMetaIncludeTrademark>true</AssemblyMetaIncludeTrademark>' }
        $manual = if ($case.Name -eq 'manual') {
            '<AssemblyAttribute Include="System.Reflection.AssemblyTrademarkAttribute"><_Parameter1>Other</_Parameter1></AssemblyAttribute>'
        }
        @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <RootNamespace>Probe</RootNamespace>
    <OptionStrict>On</OptionStrict>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <RestorePackagesPath>$([Security.SecurityElement]::Escape($cache))</RestorePackagesPath>
    <DisableImplicitNuGetFallbackFolder>true</DisableImplicitNuGetFallbackFolder>
    <NuGetAudit>false</NuGetAudit>
    <Company>Stable</Company>
    $optIn
    $($case.Props)
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="$id" Version="[$version]" />
    $manual
  </ItemGroup>
</Project>
"@ | Set-Content -LiteralPath $project
        $value = if ($enabled) { 'AssemblyMeta.Info.Trademark' } else { '"absent"' }
        if ($lang -eq 'cs') {
            @"
using Probe;
using System;
Console.WriteLine(AssemblyMeta.Info.Company + ":" + typeof(AssemblyMeta.Info).GetFields().Length + ":" + $value);
"@ | Set-Content -LiteralPath (Join-Path $dir 'Program.cs')
        } else {
            @"
Module Program
    Sub Main()
        System.Console.WriteLine(AssemblyMeta.Info.Company & ":" & GetType(AssemblyMeta.Info).GetFields().Length & ":" & $value)
    End Sub
End Module
"@ | Set-Content -LiteralPath (Join-Path $dir 'Program.vb')
        }
        dotnet restore $project --configfile $config --no-http-cache -v:q
        if ($LASTEXITCODE) { throw "$name restore failed" }
        $restored = Join-Path $cache "$id/$version/$id.$version.nupkg".ToLowerInvariant()
        $origin = Get-Content -LiteralPath (Join-Path (Split-Path $restored) '.nupkg.metadata') -Raw | ConvertFrom-Json
        if ((Resolve-Path -LiteralPath $origin.source).ProviderPath -ne $feed) { throw "Unexpected source for $id" }
        if ((Get-FileHash -LiteralPath $restored).Hash -ne $hash) { throw "$name package mismatch" }
        dotnet build $project --no-restore -c Release -warnaserror -v:q
        if ($LASTEXITCODE) { throw "$name build failed" }
        $output = @(dotnet (Join-Path $dir 'bin/Release/net10.0/Consumer.dll'))
        $expected = "Stable:$($case.Expected)"
        if ($LASTEXITCODE -or $output.Count -ne 1 -or $output[0] -cne $expected) {
            throw "$name expected [$expected], got [$output]"
        }
        Write-Host "PASS $name [$output]"
    }
}
