# AssemblyMeta

從 **1.3.0** 開始，設定 `AssemblyMetaIncludeTrademark=true` 可產生 `AssemblyMeta.Info.Trademark`，預設仍為九個欄位。參閱[移轉指南](docs/migration.md)、[診斷索引](docs/diagnostics.md)與[相容性矩陣](docs/compatibility.md)。

[English](README.md) | [简体中文](README.zh-CN.md) | **繁體中文** | [日本語](README.ja.md)

[![Verify](https://github.com/Skymly/AssemblyMeta/actions/workflows/verify.yml/badge.svg)](https://github.com/Skymly/AssemblyMeta/actions/workflows/verify.yml)
[![NuGet](https://img.shields.io/nuget/v/AssemblyMeta?label=NuGet&logo=nuget)](https://www.nuget.org/packages/AssemblyMeta)
[![GitHub Release](https://img.shields.io/github/v/release/Skymly/AssemblyMeta?label=Release)](https://github.com/Skymly/AssemblyMeta/releases)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

對標 [ThisAssembly](https://clarius.org/ThisAssembly)：基於 Roslyn 增量原始碼產生器，將 MSBuild、組件、Git、資源與字串中繼資料在編譯期產生為強型別 C# 與 Visual Basic 常數——MIT 授權，無執行階段反射樣板程式碼。

在空目錄儲存 `QuickStart.csproj` 或 `QuickStart.vbproj` 和對應的 `Program.cs` 或 `Program.vb`。執行 `dotnet run -c Release`，預期輸出 `1.0.0.0 00:00:30`。第一項是範例組件版本。

在本機驗證 1.3.0 時，請選擇已核驗的套件來源。請為直接參考保留 `PrivateAssets="all"`。中繼套件在目前專案啟用七個產生器，下游專案不會重複產生。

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

## 安裝

安裝中繼套件（或依需求單獨安裝下方子套件）：

```bash
dotnet add package AssemblyMeta --version 1.3.0
```

## 概觀

`AssemblyMeta` 中繼套件彙整七個 `IIncrementalGenerator` 子套件（`AssemblyInfo`、`Constants`、`Project`、`Metadata`、`Git`、`Resources`、`Strings`），同時支援 C# 與 Visual Basic。沒有檔案錨點的資料透過 Base64 承載進入 `build_property.*`；`Strings` 的 `.resx` 檔案走 `AdditionalFiles`，更新時間取決於 IDE 何時提供新文字與專案選項。

- 架構說明（簡體中文）：[docs/架构.md](docs/架构.md)
- 使用說明（簡體中文）：[docs/使用说明.md](docs/使用说明.md)
- 端對端驗證：`./eng/verify.ps1`
- 變更紀錄：[CHANGELOG.md](CHANGELOG.md) · 文件網站建置：`dotnet docfx docs/docfx.json` → `artifacts/docs`

## 差異化（vs ThisAssembly）

兩者皆採用 `IIncrementalGenerator`。AssemblyMeta 會產生 C# 與 Visual Basic 程式碼；檔案型應用程式（`#:package`）目前僅支援 C#。下表僅列出實際差異，其中部分屬設計取捨而非單向優勢。

| 項目 | ThisAssembly | AssemblyMeta |
|---|---|---|
| 授權 | 原始碼 MIT；2.1 起 NuGet 套件附帶 OSMF EULA：安裝時須接受，營利使用者須付維護費；無技術強制，自行編譯不受限 | SPDX `MIT`；無需接受授權，不收費 |
| 增量輸入 | AdditionalTexts 合併 AnalyzerConfigOptions，再合併 ParseOptions | 承載產生器僅接收一條承載字串與語言版本；Strings 為 resx 附加檔案加純量；七個產生器均有快取測試 |
| 換行 | 產生原始碼與多行常數值依建置 OS 而定（Windows 為 CRLF，Linux 為 LF） | C# 11+ 多行字串和 VB 將 CRLF、CR 轉為 LF。較早的 C# 逸出字串保留 CR。 |
| Strings | 執行階段依資源取值；支援附屬文化；`{0}` 與具名預留位置產生帶參數方法 | 編譯期常數；預留位置維持字面值；附屬 resx 不參與 |
| 成員型態 | `internal` 一律為 `const`；`public` 為 `=>` 屬性 | 非常數型別自動改為 `static readonly`；`public` 下統一為欄位，無法用於特性引數 |
| 命名空間 | 未設定與空白皆為全域命名空間 | 未設定採用 `RootNamespace`；僅明確空白才是全域 |
| Git | SDK 9+ 會誤截本機分支前綴（`feature/demo` 變成 `s/heads/feature/demo`）；短於 9 字元的 commit hash 導致建置失敗 | 分支依前綴剝離；短雜湊保留完整長度；亦識別 Azure DevOps 與 Jenkins PR 編號 |
| 文字資源 | 預設文字副檔名含 `.resx`，執行階段存取 `Text` 會找不到資訊清單資源 | `.resx` 預設不進入 Resources，交由 Strings 處理 |
| 命名強健性 | C# 關鍵字不跳脫；區段衝突會擲回例外導致產生器崩潰 | C# 關鍵字加上 `@`；VB 關鍵字使用方括號；VB 中僅大小寫差異回報 `AM0001`；衝突與改名回報 `AM0001`/`AM0008` |
| 診斷 | TA001–TA003 | `AM0001`–`AM0013`，拆分為產生器與 MSBuild 兩條路徑 |
| 發布 | 長期 `NUGET_API_KEY` | OIDC Trusted Publishing，限定授權推送者 |

仍不實作的項目：F#；Strings 無在地化與帶參數格式化方法；無 `Root`/`RootComment`、`Kind`、Vsix、F#。文件網站以中文為主，診斷訊息為英中雙語。

## 產生進入點

- `static partial class AssemblyMeta`。未設定 `AssemblyMetaNamespace` 時採用專案的 `RootNamespace`；明確設為空白時位於全域命名空間
- 最上層陳述式需先 `using` 該命名空間，才能直接寫 `AssemblyMeta.X`
- 各子套件會將巢狀型別掛載至該 partial 類別（`Info`、`Constants`、`Git`、`Project`、`Metadata`、`Resources`、`Strings`）

## 套件

| 套件 | 功能 |
|---|---|
| `AssemblyMeta` | 中繼套件，彙整下列七個子套件 |
| `AssemblyMeta.AssemblyInfo` | 預設九項，可選第十項 `Info.Trademark` |
| `AssemblyMeta.Constants` | `<Constant>` / `<FileConstant>` MSBuild 項目 → 強型別常數 |
| `AssemblyMeta.Project` | `<ProjectProperty>` 選擇加入的專案屬性常數 |
| `AssemblyMeta.Metadata` | `<AssemblyMetadata>` 項目常數 |
| `AssemblyMeta.Git` | Commit/Sha/Root/Url/Branch（SDK 內建 SourceLink） |
| `AssemblyMeta.Resources` | `EmbeddedResource` 強型別存取（Text/GetBytes/GetStream） |
| `AssemblyMeta.Strings` | 中性 `.resx` 編譯期常數 |

## 技術架構

每個子套件有封裝專案 `AssemblyMeta.X.csproj`、C# 產生器 `AssemblyMeta.X.Generator.csproj` 和獨立的 VB 產生器 `AssemblyMeta.X.VisualBasic.Generator.csproj`。編譯器從 `roslyn4.11/cs` 或 `roslyn4.11/vb` 載入對應的分析器和 `AssemblyMeta.Core`。編譯器 API 下限為 4.11.0。

六個區域各使用一條 Base64 承載，C# 另讀取語言版本。Strings 透過 `AdditionalFiles` 讀取中性 resx。`AM0012` 提示 Strings 可見性無效，`AM0013` 表示 VB 無法接受該型別或常值。VB 擴充使用 `Friend Partial Module AssemblyMeta`，公開常數改為 `Shared ReadOnly` 欄位。

## 測試策略

`./eng/verify.ps1` 編譯 C# 和 VB，檢查本機八個套件並執行範例與本文程式碼。通過驗證的套件來源與 SHA-256 清單位於 `artifacts/verify-<id>/`。

## 發布與參考資料

- 發布由標籤觸發，並透過 NuGet Trusted Publishing（OIDC）自動推送；請參閱 [docs/releasing.md](docs/releasing.md)。
- ThisAssembly 原始碼：[devlooped/ThisAssembly](https://github.com/devlooped/ThisAssembly)
- 關鍵 MSBuild 機制：`CompilerVisibleProperty`、`CompilerVisibleItemMetadata`、`EnableSourceControlManagerQueries`
