# AssemblyMeta

**New in 1.3.0** — Set `AssemblyMetaIncludeTrademark=true` for `AssemblyMeta.Info.Trademark`; the default nine fields are unchanged. See [migration](docs/migration.md), [diagnostics](docs/diagnostics.md) and [tested compatibility](docs/compatibility.md).

**English** | [简体中文](README.zh-CN.md) | [繁體中文](README.zh-TW.md) | [日本語](README.ja.md)

[![Verify](https://github.com/Skymly/AssemblyMeta/actions/workflows/verify.yml/badge.svg)](https://github.com/Skymly/AssemblyMeta/actions/workflows/verify.yml)
[![NuGet](https://img.shields.io/nuget/v/AssemblyMeta?label=NuGet&logo=nuget)](https://www.nuget.org/packages/AssemblyMeta)
[![GitHub Release](https://img.shields.io/github/v/release/Skymly/AssemblyMeta?label=Release)](https://github.com/Skymly/AssemblyMeta/releases)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

A take on [ThisAssembly](https://clarius.org/ThisAssembly): Roslyn incremental source generators that emit MSBuild, assembly, Git, resource, and string metadata as strongly-typed C# and Visual Basic compile-time constants — MIT-licensed with zero runtime reflection boilerplate.

Save the following as `QuickStart.csproj` or `QuickStart.vbproj` in a new directory. Add the matching `Program.cs` or `Program.vb` and run `dotnet run -c Release`. Expect `1.0.0.0 00:00:30`. The first value is the sample assembly version.

When testing 1.3.0 locally, select the verified package feed. Keep `PrivateAssets="all"` on every direct reference. The meta-package enables seven generators here. Downstream projects do not generate them again.

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <EnableSourceControlManagerQueries>false</EnableSourceControlManagerQueries>
    <OptionStrict>On</OptionStrict>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="AssemblyMeta" Version="1.3.0" PrivateAssets="all" />
    <Constant Include="Http.TimeoutSeconds" Type="int" Value="30" />
  </ItemGroup>
</Project>
```

```csharp
using System;
using QuickStart;

var version = AssemblyMeta.Info.Version;
var timeout = TimeSpan.FromSeconds(AssemblyMeta.Constants.Http.TimeoutSeconds);
Console.WriteLine($"{version} {timeout}");
```

```vb
Module Program
    Sub Main()
        Dim version As String = AssemblyMeta.Info.Version
        Dim timeout As System.TimeSpan = System.TimeSpan.FromSeconds(AssemblyMeta.Constants.Http.TimeoutSeconds)
        System.Console.WriteLine($"{version} {timeout}")
    End Sub
End Module
```

## Installation

Install the meta-package (or any individual sub-package listed below):

```bash
dotnet add package AssemblyMeta --version 1.3.0
```

## Overview

The `AssemblyMeta` meta-package aggregates seven `IIncrementalGenerator` sub-packages (`AssemblyInfo`, `Constants`, `Project`, `Metadata`, `Git`, `Resources`, and `Strings`) for both C# and Visual Basic. Payload generators receive a single Base64 `build_property.*` payload without `AdditionalFiles`; `Strings` reads `.resx` files via `AdditionalFiles`.

- Architecture (Chinese): [docs/架构.md](docs/架构.md)
- Usage guide (Chinese): [docs/使用说明.md](docs/使用说明.md)
- End-to-end verification: `./eng/verify.ps1`
- Release history: [CHANGELOG.md](CHANGELOG.md) · Docs site build: `dotnet docfx docs/docfx.json` → `artifacts/docs`

## Differences vs ThisAssembly

Both sides are `IIncrementalGenerator`. AssemblyMeta emits C# and Visual Basic; file-based apps (`#:package`) remain C# only. The table lists real differences only; some are trade-offs rather than one-way advantages.

| Aspect | ThisAssembly | AssemblyMeta |
|---|---|---|
| License | Source MIT; since 2.1 the NuGet package carries the OSMF EULA: acceptance required at install, maintenance fee for revenue users; no technical enforcement, self-built copies unconstrained | SPDX `MIT`; no license acceptance, no fee |
| Incremental input | AdditionalTexts merged with AnalyzerConfigOptions, then ParseOptions | Six payloads and neutral resx files via `AdditionalFiles` |
| Newlines | Generated source and multi-line constant values follow the build OS (CRLF on Windows, LF on Linux) | C# 11+ multiline literals and VB normalize CRLF and CR to LF. Earlier C# escaped strings preserve CR. |
| Strings | Values resolved at runtime; satellite cultures supported; `{0}` and named placeholders produce parameterized methods | Compile-time constants; placeholders stay literal; satellite resx files do not participate |
| Member shape | `internal` is always `const`; `public` is a `=>` property | Non-const types become `static readonly`; under `public` everything is a field and cannot be used in attributes |
| Namespace | Both unset and blank mean global | Unset uses `RootNamespace`; only explicit blank means global |
| Git | SDK 9+ mis-strips local branch prefixes (`feature/demo` becomes `s/heads/feature/demo`); a commit hash shorter than 9 chars fails the build | Branches stripped by prefix; short hashes keep full length; also recognizes Azure DevOps and Jenkins PR numbers |
| Text resources | Default text extensions include `.resx`; `Text` then fails to find the manifest resource | `.resx` stays out of Resources by default and goes to Strings |
| Naming robustness | C# keywords are not escaped; segment conflicts throw and crash the generator | C# keywords get `@`; VB keywords use brackets; names that differ only by case report `AM0001` in VB; conflicts and renames report `AM0001`/`AM0008` |
| Diagnostics | TA001–TA003 | `AM0001`–`AM0013`, split between generator and MSBuild paths |
| Publishing | Long-lived `NUGET_API_KEY` | OIDC Trusted Publishing restricted to named pushers |

Still out of scope: F#; Strings has no localization and no parameterized formatting methods; no `Root`/`RootComment`, `Kind`, or VSIX. The docs site stays Chinese; diagnostic messages are bilingual English/Chinese.

## Entry point

- `static partial class AssemblyMeta`. Uses the project's `RootNamespace` when `AssemblyMetaNamespace` is unset; explicit blank means the global namespace
- Top-level statements need a `using` for that namespace to write `AssemblyMeta.X` directly
- Each sub-package attaches nested types to that partial class (`Info`, `Constants`, `Git`, `Project`, `Metadata`, `Resources`, `Strings`)

## Packages

| Package | Purpose |
|---|---|
| `AssemblyMeta` | Meta-package aggregating the seven sub-packages below |
| `AssemblyMeta.AssemblyInfo` | Nine by default, plus optional `Info.Trademark` |
| `AssemblyMeta.Constants` | `<Constant>` / `<FileConstant>` MSBuild items → strongly-typed constants |
| `AssemblyMeta.Project` | `<ProjectProperty>` opt-in project property constants |
| `AssemblyMeta.Metadata` | `<AssemblyMetadata>` item constants |
| `AssemblyMeta.Git` | Commit/Sha/Root/Url/Branch (SDK built-in SourceLink) |
| `AssemblyMeta.Resources` | `EmbeddedResource` strongly-typed access (Text/GetBytes/GetStream) |
| `AssemblyMeta.Strings` | Neutral .resx compile-time constants |

## Architecture

Each package has a packaging project (`AssemblyMeta.X.csproj`) and two independent generators (`AssemblyMeta.X.Generator.csproj` for C# and `AssemblyMeta.X.VisualBasic.Generator.csproj` for VB). The compilers load the matching analyzer and `AssemblyMeta.Core` from the `roslyn4.11/cs` or `roslyn4.11/vb` directory. The compiler API floor is 4.11.0.

Six areas receive separate Base64 payloads. The C# generators also read the language version. Strings reads neutral resx files using `AdditionalFiles`. `AM0012` warns about invalid visibility in Strings. `AM0013` rejects unsupported VB types and literals. VB extends `Friend Partial Module AssemblyMeta`. Public constants become `Shared ReadOnly` fields.

## Testing

`./eng/verify.ps1` compiles C# and VB, checks eight local packages and runs the samples and this example. The verified feed and SHA-256 manifest are under `artifacts/verify-<id>/`.

## Release & References

- Releases are tag-triggered via NuGet Trusted Publishing (OIDC); see [docs/releasing.md](docs/releasing.md).
- ThisAssembly source: [devlooped/ThisAssembly](https://github.com/devlooped/ThisAssembly)
- Key MSBuild mechanisms: `CompilerVisibleProperty`, `CompilerVisibleItemMetadata`, `EnableSourceControlManagerQueries`
