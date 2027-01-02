# AssemblyMeta 兼容矩阵

1.3.0 包以默认语言设置验证 C# 和 VB 的 `netstandard2.0`、`net8.0`、`net10.0`。C# 7.3 不发射 nullable 指令，VB 使用可折叠的 ChrW。验证见 `eng/test-boundaries.ps1`。

## 已发布的 1.2.0

**消费发布包不要求安装仓库的 SDK 10.0.303。** Windows 11 命令行上，最低实测组合是 SDK 8.0.428、Roslyn 4.11.0、net8.0。这里测的是 NuGet 发布的元包及其依赖，不是当前源码打出的包。[6]

## 开发环境与消费者

开发仓库的 `global.json` 从 10.0.303 起按 `latestFeature` 选择同一主、次版本内可用的较新功能带及补丁，不自动跨到 11；`.github/workflows/verify.yml` 也读取该文件。[5] 仓库的 `Directory.Build.props` 不是消费者项目的语言设置。

| SDK / 消费者目标框架 | csc、vbc 版本（实测） | C# 默认 / 10 | VB 默认 / 16.9，Option Strict On |
| --- | --- | --- | --- |
| 8.0.428 / net8.0 | 4.11.0-3.25569.22 | 通过 / 通过 | 通过 / 通过 |
| 9.0.321 / net9.0 | 4.14.0-3.26064.1 | 通过 / 通过 | 通过 / 通过 |
| 10.0.303 / net10.0 | 5.6.0-2.26377.103 | 通过 / 通过 | 通过 / 通过 |
| 11.0.100 / net11.0 | 5.12.0-1.26529.118 | 通过 / 通过 | 通过 / 通过 |

“默认”不显式设置 `LangVersion`。例如 net8.0 默认 C# 12；显式指定 C# 10 或 VB 16.9 限制可用语法，不会把宿主 Roslyn 降级。[3][4] 这些是通过的样本，不是语言下限。未验证更旧语法、其他目标框架、跨 SDK/框架组合、非 Windows 平台或所有模块的生成语法。

## 包内证据与官方对应关系

- **包内实查**：元包没有 DLL；nuspec 对 `AssemblyMeta.` 下的 AssemblyInfo、Constants、Git、Metadata、Project、Resources、Strings 都声明 `version="1.2.0" include="All"`。七个子包均无其他 NuGet 依赖。每个子包在 `analyzers/dotnet/roslyn4.11/cs/` 放 `AssemblyMeta.<模块>.Generator.dll`，在同级 `vb/` 放 `AssemblyMeta.<模块>.VisualBasic.Generator.dll`，两处均带 `AssemblyMeta.Core.dll`。除 Strings 外还有 `tasks/netstandard2.0/` 下的 Tasks 和 Core DLL；任务的目标框架不等于消费者框架要求。
- **官方资料推断**：结合包路径和`CHANGELOG.md`，以 Roslyn 4.11 为宿主候选起点。微软将 Microsoft.CodeAnalysis 4.11.0 对应到 Visual Studio 2022 17.11，SDK 8.0.4xx 随 17.11 交付；10.0.3xx 对应 18.6。[1][2] 因此选本机 8.0.4xx 的 8.0.428 实测。未测 8.0.400、之前的功能带或 Roslyn 4.10，不能断言某一补丁是硬下限。
- **IDE 未验证**：上述对应关系不是 IDE 验收。未在 Visual Studio、VS Code 或 Rider 内检查设计时生成、补全、诊断或增量刷新；CLI 成功不保证这些行为。

## 复验

在仓库根目录使用 Python 3.10+、可访问 api.nuget.org 的网络和对应 SDK、运行时。可按本机已安装版本分批执行，省略参数则依次跑表中四版：

```powershell
python eng/compatibility.py 8.0.428 9.0.321
python eng/compatibility.py 10.0.303
python eng/compatibility.py 11.0.100
```

`eng/compatibility.py` 每次在 `artifacts/A5/run-*/` 新建隔离源和包缓存，下载八个发布包，检查依赖和分析器，屏蔽仓库构建属性，用 `rollForward=disable` 核对 SDK。每个消费者只引用元包，关闭 Git 查询，Release 编译并运行，要求 `AssemblyMeta.Constants.Probe` 和 `AssemblyMeta.Info.Configuration` 依次输出 `a5-ok` 和 `Release`。这是生成及取值检查，不是七模块逐项功能验收。

`packages.json` 记录下载地址、SHA-256、依赖和 DLL；`results.json` 逐例写入成功结果，失败时检查对应项目的 `probe.log` 和 `obj/Release/<目标框架>/generated/`。每个 SDK 应有四条结果；中断后可按 SDK 重跑，不把不完整批次算作通过。

## Sources

[1] https://learn.microsoft.com/en-us/visualstudio/extensibility/roslyn-version-support?view=vs-2022
[2] https://learn.microsoft.com/en-us/dotnet/core/porting/versioning-sdk-msbuild-vs
[3] https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-versioning
[4] https://learn.microsoft.com/en-us/dotnet/visual-basic/language-reference/configure-language-version
[5] https://learn.microsoft.com/en-us/dotnet/core/tools/global-json
[6] https://www.nuget.org/packages/AssemblyMeta/1.2.0
