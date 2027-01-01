"""Probe published AssemblyMeta packages without importing repository build settings."""
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import urllib.request
import xml.etree.ElementTree as ET
from zipfile import ZipFile

VERSION = '1.2.0'
MODULES = 'AssemblyInfo Constants Git Metadata Project Resources Strings'.split()
ROOT = Path(__file__).resolve().parents[1] / 'artifacts' / 'A5'
SOURCES = {
    'cs': '''using Probe;
class Program {
    static void Main() {
        System.Console.WriteLine(AssemblyMeta.Constants.Probe);
        System.Console.WriteLine(AssemblyMeta.Info.Configuration);
    }
}''',
    'vb': '''Module Program
    Sub Main()
        System.Console.WriteLine(AssemblyMeta.Constants.Probe)
        System.Console.WriteLine(AssemblyMeta.Info.Configuration)
    End Sub
End Module''',
}


def package(feed, module):
    name = 'AssemblyMeta' + ('.' + module if module else '')
    key = name.lower()
    path = feed / f'{key}.{VERSION}.nupkg'
    url = f'https://api.nuget.org/v3-flatcontainer/{key}/{VERSION}/{path.name}'
    with urllib.request.urlopen(url, timeout=60) as response:
        path.write_bytes(response.read())
    with ZipFile(path) as archive:
        spec = ET.fromstring(archive.read(name + '.nuspec'))
        deps = sorted((d.get('id'), d.get('version'), d.get('include'))
                      for d in spec.findall('.//{*}dependency'))
        expected = [] if module else [('AssemblyMeta.' + m, VERSION, 'All') for m in MODULES]
        if deps != expected:
            raise ValueError((name, deps))
        dlls = sorted(n for n in archive.namelist() if n.endswith('.dll'))
        if module:
            for lang, suffix in [('cs', ''), ('vb', '.VisualBasic')]:
                prefix = f'analyzers/dotnet/roslyn4.11/{lang}/'
                for dll in ('AssemblyMeta.Core.dll', name + suffix + '.Generator.dll'):
                    if prefix + dll not in dlls:
                        raise ValueError(prefix + dll)
    return dict(url=url, sha256=hashlib.sha256(path.read_bytes()).hexdigest(), dlls=dlls, deps=deps)


def probe(run, sdk, lang, version):
    tfm = 'net' + sdk.split('.')[0] + '.0'
    work = run / sdk / (lang + version)
    work.mkdir(parents=True)
    print(work, flush=True)
    env = dict(os.environ, DOTNET_CLI_HOME=str(run), DOTNET_NOLOGO='1',
               DOTNET_CLI_TELEMETRY_OPTOUT='1', NUGET_PACKAGES=str(run / 'packages'))

    def dotnet(*args):
        result = subprocess.run(['dotnet', *args], cwd=work, env=env, stdout=subprocess.PIPE,
                                stderr=subprocess.STDOUT, text=True, errors='replace')
        with (work / 'probe.log').open('a', encoding='utf8') as log:
            print(args, result.stdout, file=log)
        if result.returncode:
            raise RuntimeError(result.stdout)
        return result.stdout.strip()

    (work / 'global.json').write_text(json.dumps({'sdk': {'version': sdk, 'rollForward': 'disable'}}))
    if dotnet('--version') != sdk:
        raise ValueError(sdk)
    base = next(line.split('[', 1)[1].rstrip(']') for line in dotnet('--list-sdks').splitlines()
                if line.startswith(sdk + ' ['))
    compiler = Path(base) / sdk / 'Roslyn' / 'bincore' / ('csc.dll' if lang == 'cs' else 'vbc.dll')
    roslyn = dotnet(str(compiler), '-version')
    (work / ('Program.' + lang)).write_text(SOURCES[lang])
    (work / ('Probe.' + lang + 'proj')).write_text(f'''<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>{tfm}</TargetFramework>
    <LangVersion Condition="'{version}' != 'default'">{version}</LangVersion>
    <EnableSourceControlManagerQueries>false</EnableSourceControlManagerQueries>
    <OptionStrict>On</OptionStrict>
    <RootNamespace>Probe</RootNamespace>
    <EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>
    <UseSharedCompilation>false</UseSharedCompilation>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <NuGetAudit>false</NuGetAudit>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="AssemblyMeta" Version="[{VERSION}]" />
    <Constant Include="Probe" Value="a5-ok" />
  </ItemGroup>
</Project>''')
    dotnet('restore', '--configfile', str(run / 'NuGet.Config'))
    dotnet('build', '-c', 'Release', '--no-restore')
    output = dotnet(f'bin/Release/{tfm}/Probe.dll')
    if output.splitlines() != ['a5-ok', 'Release']:
        raise ValueError(output)
    return dict(sdk=sdk, tfm=tfm, compiler=roslyn, language=lang, version=version, output=output)


def main():
    ROOT.mkdir(parents=True, exist_ok=True)
    run = Path(tempfile.mkdtemp(dir=ROOT, prefix='run-'))
    feed = run / 'feed'
    feed.mkdir()
    print(run, flush=True)
    packages = [package(feed, m) for m in ['', *MODULES]]
    (run / 'packages.json').write_text(json.dumps(packages, indent=2))
    for suffix in ['props', 'targets']:
        (run / ('Directory.Build.' + suffix)).write_text('<Project />')
    (run / 'Directory.Packages.props').write_text('<Project />')
    (run / 'NuGet.Config').write_text('''<configuration><packageSources><clear/>
      <add key="published" value="feed"/></packageSources>
      <fallbackPackageFolders><clear/></fallbackPackageFolders></configuration>''')
    results = []
    for sdk in sys.argv[1:] or ['8.0.428', '9.0.321', '10.0.303', '11.0.100']:
        for lang, version in [('cs', 'default'), ('vb', 'default'), ('cs', '10'), ('vb', '16.9')]:
            row = probe(run, sdk, lang, version)
            print(row, flush=True)
            results.append(row)
            (run / 'results.json').write_text(json.dumps(results, indent=2))


if __name__ == '__main__':
    main()
