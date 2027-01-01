param(
    [Alias('PackageDirectory', 'Feed')]
    [string]$PackageDir = (Join-Path $PSScriptRoot '../artifacts/packages'),
    [string]$WorkRoot = (Join-Path $PSScriptRoot '../artifacts')
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$feed = (Resolve-Path -LiteralPath $PackageDir).ProviderPath
$props = [xml](Get-Content -LiteralPath (Join-Path $root 'Directory.Build.props') -Raw)
$version = $props.Project.PropertyGroup.AssemblyMetaPackageVersion
if (!$version) { throw 'Missing AssemblyMetaPackageVersion' }
$commit = git -C $root rev-parse HEAD
if ($LASTEXITCODE -ne 0) { throw 'Cannot resolve HEAD for the Git consumer' }

# All projects receive the same inputs, even for modules not referenced.
$probes = [ordered]@{
    AssemblyInfo = @('Info.Company', 'MatrixCo')
    Constants    = @('Constants.Banner', 'constant')
    Project      = @('Project.AssemblyName', 'Consumer')
    Metadata     = @('Metadata.DemoKey', 'metadata')
    Git          = @('Git.Commit', $commit)
    Resources    = @('Resources.Note.Text', 'resource')
    Strings      = @('Strings.Hello', 'hello')
}
$cases = @($probes.Keys) + @('Constants+Project', 'Resources+Strings', 'AssemblyMeta')
$run = Join-Path $WorkRoot "consumers/$([IO.Path]::GetRandomFileName())"
New-Item -ItemType Directory -Path $run | Out-Null
Write-Host "AssemblyMeta $version | feed: $feed | consumers: $run"
# Stop upward discovery of repository build settings and NuGet sources.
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

$projects = foreach ($lang in 'cs', 'vb') {
    foreach ($case in $cases) {
        $name = "$lang-$case"
        $dir = Join-Path $run $name
        $cache = Join-Path $run "packages/$name"
        $project = Join-Path $dir "$name.${lang}proj"
        New-Item -ItemType Directory -Path $dir | Out-Null
        $modules = @($case.Split('+'))
        $ids = @($modules | ForEach-Object { "AssemblyMeta.$_" })
        if ($case -eq 'AssemblyMeta') {
            $modules = @($probes.Keys)
            $ids = @('AssemblyMeta')
        }
        $references = foreach ($id in $ids) {
            "<PackageReference Include=`"$id`" Version=`"[$version]`" />"
        }
        @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <AssemblyName>Consumer</AssemblyName>
    <RestorePackagesPath>$([Security.SecurityElement]::Escape($cache))</RestorePackagesPath>
    <RootNamespace>Matrix</RootNamespace>
    <OptionStrict>On</OptionStrict>
    <Company>MatrixCo</Company>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <NuGetAudit>false</NuGetAudit>
    <DisableImplicitNuGetFallbackFolder>true</DisableImplicitNuGetFallbackFolder>
  </PropertyGroup>
  <ItemGroup>
    $references
    <Constant Include="Banner" Value="constant" />
    <AssemblyMetadata Include="DemoKey" Value="metadata" />
    <EmbeddedResource Include="Note.txt" />
  </ItemGroup>
</Project>
"@ | Set-Content -LiteralPath $project
        Set-Content -LiteralPath (Join-Path $dir 'Note.txt') -NoNewline -Value 'resource'
        Set-Content -LiteralPath (Join-Path $dir 'Strings.resx') -Value '<root><data name="Hello"><value>hello</value></data></root>'

        # Compile direct member access; reflect both public and nonpublic modules.
        $members = foreach ($module in $modules) { $probes[$module][0] }
        $expected = foreach ($module in $modules) { $probes[$module][1] }
        $types = $members | ForEach-Object { $_.Split('.')[0] } | Sort-Object
        if ($lang -eq 'cs') {
            $lines = foreach ($member in $members) { "Console.WriteLine(AssemblyMeta.$member);" }
            @"
using Matrix;
using System;
using System.Reflection;
$lines
foreach (var t in typeof(AssemblyMeta).GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
    Console.WriteLine(t.Name);
"@ | Set-Content -LiteralPath (Join-Path $dir 'Program.cs')
        } else {
            $lines = foreach ($member in $members) { "Console.WriteLine(AssemblyMeta.$member)" }
            @"
Imports System.Reflection
Module Program
    Sub Main()
        $($lines -join "`n        ")
        For Each t As System.Type In GetType(AssemblyMeta).GetNestedTypes(BindingFlags.Public Or BindingFlags.NonPublic)
            Console.WriteLine(t.Name)
        Next
    End Sub
End Module
"@ | Set-Content -LiteralPath (Join-Path $dir 'Program.vb')
        }

        [pscustomobject]@{
            Name = $name; Dir = $dir; Cache = $cache; Project = "$name/$name.${lang}proj"
            Modules = $modules; Expected = $expected; Types = $types
        }
    }
}

# One solution amortizes SDK startup without sharing project assets or package caches.
$solution = Join-Path $run 'Consumers.slnx'
$entries = $projects | ForEach-Object { "<Project Path=`"$($_.Project)`" />" }
Set-Content -LiteralPath $solution -Value "<Solution>$entries</Solution>"
dotnet restore $solution --configfile $config --no-http-cache -m:2 -v:q
if ($LASTEXITCODE) { throw 'Consumer restore failed' }
foreach ($item in $projects) {
    $name = $item.Name
    $dir = $item.Dir
    $cache = $item.Cache
    $modules = $item.Modules
    $assets = Get-Content -LiteralPath (Join-Path $dir 'obj/project.assets.json') -Raw | ConvertFrom-Json -AsHashtable
    $packages = @($modules | ForEach-Object { "AssemblyMeta.$_" })
    if ($name -like '*-AssemblyMeta') { $packages += 'AssemblyMeta' }
    if (Compare-Object @($packages | ForEach-Object { "$_/$version" }) @($assets.libraries.Keys)) {
        throw "$name unexpected packages: $($assets.libraries.Keys)"
    }
    foreach ($id in $packages) {
        $local = Join-Path $feed "$id.$version.nupkg"
        $restored = Join-Path $cache "$id/$version/$id.$version.nupkg".ToLowerInvariant()
        $metadata = Get-Content -LiteralPath (Join-Path (Split-Path $restored) '.nupkg.metadata') -Raw | ConvertFrom-Json
        if ((Resolve-Path -LiteralPath $metadata.source).ProviderPath -ne $feed -or
            (Get-FileHash -LiteralPath $local).Hash -ne (Get-FileHash -LiteralPath $restored).Hash) {
            throw "$name did not restore $local"
        }
    }
}
dotnet build $solution -c Release --no-restore -warnaserror -m:2 -v:q
if ($LASTEXITCODE) { throw 'Consumer build failed' }
foreach ($item in $projects) {
    $name = $item.Name
    $dir = $item.Dir
    $expected = $item.Expected
    $types = $item.Types
    $output = @(dotnet (Join-Path $dir 'bin/Release/net10.0/Consumer.dll'))
    if ($LASTEXITCODE) { throw "$name run failed" }
    $values = $output | Select-Object -First $item.Modules.Count
    $actualTypes = $output | Select-Object -Skip $item.Modules.Count | Sort-Object
    if (($values -join "`n") -cne ($expected -join "`n") -or ($actualTypes -join ',') -cne ($types -join ',')) {
        throw "$name expected [$expected] [$types], got [$values] [$actualTypes]"
    }
    Write-Host "PASS $name [$values] [$actualTypes]"
}
Write-Host "$($projects.Count) consumer cases passed."
