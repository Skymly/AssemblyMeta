#requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$Feed,
    [string]$WorkRoot = (Join-Path $PSScriptRoot '../artifacts'),
    [string]$FrameworkSource = ($env:ASSEMBLYMETA_FRAMEWORK_SOURCE ?? 'https://api.nuget.org/v3/index.json')
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$version = ([xml](Get-Content "$root/Directory.Build.props" -Raw)).Project.PropertyGroup.AssemblyMetaPackageVersion
$dir = (New-Item -ItemType Directory "$WorkRoot/boundaries-$([IO.Path]::GetRandomFileName())").FullName
$feed = (Resolve-Path -LiteralPath $Feed).ProviderPath
Write-Host "Boundary projects $dir"
@"
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$([Security.SecurityElement]::Escape($feed))" />
    <add key="framework" value="$([Security.SecurityElement]::Escape($FrameworkSource))" />
  </packageSources>
  <fallbackPackageFolders><clear /></fallbackPackageFolders>
  <packageSourceMapping>
    <clear />
    <packageSource key="local"><package pattern="AssemblyMeta"/><package pattern="AssemblyMeta.*"/></packageSource>
    <packageSource key="framework"><package pattern="*"/></packageSource>
  </packageSourceMapping>
</configuration>
"@ | Set-Content "$dir/NuGet.Config"
@'
<Project>
  <PropertyGroup>
    <RootNamespace>Probe</RootNamespace>
    <RestorePackagesPath>$(MSBuildThisFileDirectory)cache</RestorePackagesPath>
    <EnableSourceControlManagerQueries>false</EnableSourceControlManagerQueries>
    <EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>
    <OptionStrict>On</OptionStrict>
    <OptionExplicit>On</OptionExplicit>
    <OptionInfer>Off</OptionInfer>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <NuGetAudit>false</NuGetAudit>
  </PropertyGroup>
</Project>
'@ | Set-Content "$dir/Directory.Build.props"
'<Project />' | Set-Content "$dir/Directory.Build.targets"
'<Project />' | Set-Content "$dir/Directory.Packages.props"

# Intentionally omit PrivateAssets. The direct project must work on the first restore,
# before NuGet has imported any package targets. Its same-namespace friends must not generate.
$projects = foreach ($lang in 'cs','vb') {
    foreach ($kind in 'Single','Meta') {
        $id = if ($kind -eq 'Meta') { 'AssemblyMeta' } else { 'AssemblyMeta.Constants' }
        $name = "$kind$lang"
        $lib = (New-Item -ItemType Directory "$dir/Lib$name/Docs").Parent.FullName
        $app = (New-Item -ItemType Directory "$dir/Friend$name").FullName
        'ok' | Set-Content "$lib/System.txt" -NoNewline
        'cached' | Set-Content "$lib/_text.txt" -NoNewline
        'hi' | Set-Content "$lib/Docs/Manifest.txt" -NoNewline
        '<root><data name="Key"><value>A&#x7F;B</value></data></root>' | Set-Content "$lib/Strings.resx"
        '<root><data name="Other"><value>hello</value></data></root>' | Set-Content "$lib/Msg.resx"
        @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFrameworks>netstandard2.0;net8.0;net10.0</TargetFrameworks></PropertyGroup>
  <ItemGroup>
    <PackageReference Include="$id" Version="[$version]" />
    <InternalsVisibleTo Include="Friend$name" />
    <Constant Include="Hidden" Value="works" />
    <Constant Include="NullChar" Type="char" Value="'\0'" />
    <EmbeddedResource Include="System.txt" LogicalName="  alias  " />
    <EmbeddedResource Include="_text.txt" />
    <EmbeddedResource Include="Docs/Manifest.txt" ManifestResourceName="IgnoredBase" />
    <EmbeddedResource Update="Strings.resx" Link="A#B/Strings.resx" />
    <EmbeddedResource Update="Msg.resx" AssemblyMetaResource="true" />
  </ItemGroup>
</Project>
"@ | Set-Content "$lib/Lib$name.$($lang)proj"
        @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType></PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="../Lib$name/Lib$name.$($lang)proj" />
    <AdditionalFiles Include="../Lib$name/Strings.resx" />
  </ItemGroup>
</Project>
"@ | Set-Content "$app/Friend$name.$($lang)proj"
        if ($kind -eq 'Single' -and $lang -eq 'cs') {
            'return Probe.AssemblyMeta.Constants.Hidden == "works" && Probe.AssemblyMeta.Constants.NullChar == ''\0'' ? 0 : 1;' |
                Set-Content "$app/Program.cs"
        } elseif ($kind -eq 'Single') {
            @'
Module Program
    Function Main() As Integer
        Return If(AssemblyMeta.Constants.Hidden = "works" AndAlso AscW(AssemblyMeta.Constants.NullChar) = 0, 0, 1)
    End Function
End Module
'@ | Set-Content "$app/Program.vb"
        } elseif ($lang -eq 'cs') {
            @'
using R = Probe.AssemblyMeta.Resources;
const string value = Probe.AssemblyMeta.Strings.A_B.Key;
using var stream = R.Docs.Manifest.GetStream();
using var compiled = R.Msg.GetStream();
using var reader = new System.Resources.ResourceReader(compiled);
var entries = reader.GetEnumerator();
return Probe.AssemblyMeta.Constants.Hidden == "works" && value == "A\u007fB"
    && R.System.Text == "ok" && R._text.Text == "cached" && stream.Length == 2 && R.Msg.GetBytes().Length == compiled.Length
    && entries.MoveNext() && (string)entries.Value == "hello" ? 0 : 1;
'@ | Set-Content "$app/Program.cs"
        } else {
            @'
Imports R = Probe.AssemblyMeta.Resources
Module Program
    Function Main() As Integer
        Const value As String = Global.Probe.AssemblyMeta.Strings.A_B.Key
        Using stream As Global.System.IO.Stream = R.Docs.Manifest.GetStream(),
              compiled As Global.System.IO.Stream = R.Msg.GetStream(),
              reader As New Global.System.Resources.ResourceReader(compiled)
            Dim entries As Global.System.Collections.IDictionaryEnumerator = reader.GetEnumerator()
            Return If(AssemblyMeta.Constants.Hidden = "works" AndAlso value = ("A" & ChrW(127) & "B") AndAlso
                R.System.Text = "ok" AndAlso R._text.Text = "cached" AndAlso stream.Length = 2 AndAlso R.Msg.GetBytes().Length = compiled.Length AndAlso
                entries.MoveNext() AndAlso CStr(entries.Value) = "hello", 0, 1)
        End Using
    End Function
End Module
'@ | Set-Content "$app/Program.vb"
        }
        "Lib$name/Lib$name.$($lang)proj"
        "Friend$name/Friend$name.$($lang)proj"
    }
}
$entries = $projects | ForEach-Object { '<Project Path="' + $_ + '" />' }
"<Solution>$entries</Solution>" | Set-Content "$dir/Graph.slnx"
foreach ($pass in 1,2) {
    Write-Host "Restore and rebuild $pass"
    dotnet restore "$dir/Graph.slnx" --configfile "$dir/NuGet.Config" --force --no-http-cache -m:3
    if ($LASTEXITCODE) { throw "Restore $pass failed" }
    dotnet build "$dir/Graph.slnx" -c Release --no-restore -t:Rebuild -m:3 -nr:false
    if ($LASTEXITCODE) { throw "Graph build $pass failed" }
    foreach ($project in $projects) {
        $name = [IO.Path]::GetFileNameWithoutExtension($project)
        $expected = if ($name.StartsWith('Friend')) { 0 } elseif ($name.StartsWith('LibMeta')) { 21 } else { 3 }
        $sources = @(Get-ChildItem "$dir/$name/obj" -Recurse -File -Filter 'AssemblyMeta.*.g.*')
        if ($sources.Count -ne $expected) { throw "$name generated $($sources.Count) files, expected $expected" }
        if ($name.StartsWith('Friend')) {
            dotnet "$dir/$name/bin/Release/net10.0/$name.dll"
            if ($LASTEXITCODE) { throw "$name resource or constant mismatch" }
        }
        Write-Host "PASS $name restore=$pass generated=$expected"
    }
    foreach ($package in Get-ChildItem $feed -Filter '*.nupkg') {
        $id = $package.Name.Substring(0, $package.Name.Length - ".$version.nupkg".Length).ToLowerInvariant()
        $folder = "$dir/cache/$id/$version"
        $metadata = Get-Content "$folder/.nupkg.metadata" -Raw | ConvertFrom-Json
        $hash = (Get-FileHash "$folder/$id.$version.nupkg").Hash
        if ($hash -ne (Get-FileHash $package.FullName).Hash -or (Resolve-Path $metadata.source).ProviderPath -ne $feed) {
            throw "Unexpected package $id"
        }
        Write-Host "Verified $id $hash $($metadata.source)"
    }
}
