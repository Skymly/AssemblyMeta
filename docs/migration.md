# 从 ThisAssembly 2.1.6 迁移到 AssemblyMeta

对照的是 ThisAssembly 正式包 **2.1.6** 内的 README、依赖清单和清单所指的源码提交 `7e7298355e1de89fb73d89514f4b982670325c18`，不是浮动的 main 分支。[1] 目标是 AssemblyMeta 1.3.0 的默认行为。先替换引用，再改调用；**不要全局替换类名后就假定行为相同**。优先找出格式化方法、运行时本地化和对外公开的成员。

## 替换引用和入口

用元包时，在消费项目中删掉 `ThisAssembly`，换成下面的引用。只用部分模块时，按表逐个换子包，不必再引元包。上游包声明要求接受许可；这里的对照和验证都不要求安装它。[1]

```xml
<PropertyGroup>
  <AssemblyMetaNamespace>Migration.Generated</AssemblyMetaNamespace>
  <AssemblyMetaVisibility>internal</AssemblyMetaVisibility>
</PropertyGroup>
<ItemGroup>
  <PackageReference Include="AssemblyMeta" Version="[$(AssemblyMetaPackageVersion)]" />
</ItemGroup>
```

仓库样例从根 `Directory.Build.props` 取得 `AssemblyMetaPackageVersion`。移到自己的项目时，请定义该属性或换成可用的确切包版本。

- `ThisAssemblyNamespace` 默认全局，`ThisAssemblyVisibility` 默认 `internal`。[1] 改为 `AssemblyMetaNamespace` 后，不写就用 `RootNamespace`。要保留全局入口，在项目文件中显式写 `<AssemblyMetaNamespace />`，不要把空值放在提前导入的 `Directory.Build.props`。同步改 `using`、别名及手写 partial；新根类是 `static partial class AssemblyMeta`。
- `ThisAssemblyVisibility=public` 时，上游 Constants 模板将常量改为表达式体静态属性。[6][8][9] `AssemblyMetaVisibility=public` 则生成 `static readonly` 数据字段，不是属性。检查反射、绑定和旧二进制调用方，必要时保留转发属性并重新编译。两者的公开形式都不能用于特性实参。默认 internal 下，AssemblyMeta 对合格类型生成 `const`，其余用 `static readonly`；资源访问器仍是属性和方法。

## 七个模块逐项对照

表中 `旧` 代表 `ThisAssembly`，`新` 代表 `AssemblyMeta`。项目片段默认两边共用；上游各包的示例见正式包 README。[1]

| 旧包 → 新包 | 项目输入 | 旧调用 → 新调用 | 必查差异 |
| --- | --- | --- | --- |
| `ThisAssembly.AssemblyInfo` → `AssemblyMeta.AssemblyInfo` | `<Company>Contoso</Company>` | `旧.Info.Company` → `新.Info.Company` | 上游 targets 从 `AssemblyAttribute` 筛选并取首参数，排除 Metadata。[7] 新版默认固定九项，即使缺值也有成员；不能假设额外特性自动映射。 |
| `ThisAssembly.Constants` → `AssemblyMeta.Constants` | `<Constant Include="Http.TimeoutSeconds" Value="10" Type="int" />` | `旧.Constants.Http.TimeoutSeconds` → `新.Constants.Http.TimeoutSeconds` | 点号分层。另用 `FileConstant` 时核对路径：新值统一 `/`，不要按反斜杠拆分。检查名称清洗后的冲突和公开字段。 |
| `ThisAssembly.Project` → `AssemblyMeta.Project` | `<Channel>preview</Channel>` 和 `<ProjectProperty Include="Channel" />` | `旧.Project.Channel` → `新.Project.Channel` | 仍可用分号列表。新包默认含 `AssemblyName`、`RootNamespace` 等；目标框架短名要另点名 `TargetFramework`，不能拿 `TargetFrameworkVersion` 替代。 |
| `ThisAssembly.Metadata` → `AssemblyMeta.Metadata` | `<AssemblyMetadata Include="Region" Value="EU" />` | `旧.Metadata.Region` → `新.Metadata.Region` | 保留 SDK 项，不要改写成源码特性。新包只读项目项，不扫描手写特性；含点的键生成嵌套成员。 |
| `ThisAssembly.Git` → `AssemblyMeta.Git` | `<PublishRepositoryUrl>true</PublishRepositoryUrl>`（需要地址时） | `旧.Git.Sha` → `新.Git.Sha` | 同名不保证 CI 分支或短提交号相同，见下文。[4] |
| `ThisAssembly.Resources` → `AssemblyMeta.Resources` | `<EmbeddedResource Include="Note.txt" />` | `旧.Resources.Note.Text` → `新.Resources.Note.Text` | 检查扩展名、动态项时点和二进制读取方式。[2] |
| `ThisAssembly.Strings` → `AssemblyMeta.Strings` | `Strings.resx` 中 `User_Welcome` 为 `Hello {0}` | `旧.Strings.User.Welcome("Ada")` → `string.Format(新.Strings.User.Welcome, "Ada")` | 只保留中性文本时才等价；需要翻译时用下面的资源查找。[3][5] |

## 哪些调用需要重写

**字符串。** 上游从中性 resx 生成访问器，简单键是运行时属性，带占位符的键可生成方法，内部通过 `ResourceManager` 查找；上游还支持 `{date:yyyy-MM}` 一类命名参数。[1][3][5] AssemblyMeta 不生成这些方法。它把中性字符串原样写入字段，切换 `CurrentUICulture` 不会改变字段值。键的 `_` 和 `.` 都分层，文件相对路径也参与命名，末尾的 `Strings` 段去掉。例如 `UI/Strings.resx` 的 `User_Welcome` 是 `AssemblyMeta.Strings.UI.User.Welcome`。SDK 已默认收集 resx，不重复 Include。

只需中性文本时，显式调用 `string.Format`；命名参数先在所有语言中统一改成位置参数，如 `{0:yyyy-MM}`，并核对顺序和格式。需要法语等翻译时保留卫星文件，用**实际清单基名和原始键**查找，而不是把生成成员路径当键：

```csharp
using System.Globalization;
using System.Resources;
using Meta = Migration.Generated.AssemblyMeta;

var manager = new ResourceManager("Migration.Strings", typeof(Meta).Assembly);
var template = manager.GetString("User_Welcome", CultureInfo.CurrentUICulture)
    ?? Meta.Strings.User.Welcome;
var greeting = string.Format(CultureInfo.CurrentCulture, template, "Ada");
```

**嵌入资源。** 上游用 `EmbeddedResourceStringExtensions` 或 `Kind="Text"` 选择文本，并示例在 `PrepareEmbeddedResources` 前动态加入资源。[1][2] 迁移后改到 `BeforeTargets="PrepareResourceNames"`。每个纳入项都有缓存的 UTF-8 `Text`，不能凭它存在就判断文件是文本。二进制用 `GetBytes()` 或 `using var stream = AssemblyMeta.Resources.Note.GetStream();`，每次重新打开。默认 resx 交给 Strings；用 `AssemblyMetaResource="false"` 排除，或 `true` 纳入编译后的 resx 清单项。

**Git。** 两边都有 `Commit`、`Sha`、`Root`、`Url`、`Branch` 和 `InitializeGitInformation`。上游 2.1.6 的 targets 直接从 `BUILD_SOURCEBRANCH` 处理 Azure 分支，查询未启用时写入生成常量的是 `[pending build]`，不要把 README 的“空”当成空字符串。[1][4] AssemblyMeta 优先采用已有 `RepositoryBranch`，否则按 CI、SourceLink、允许查询时的 HEAD 回退；Azure PR 可按编号得到 `pr15`。已有 `RepositorySha` 优先，否则取提交号前九位，不足九位取全长。非空根路径以 `/` 结尾；未显式给出 `RepositoryUrl` 时要开启 `PublishRepositoryUrl` 才填地址。设计时默认只生成占位值，不把占位符写回仓库属性。不要把占位符或分支格式当作发布条件。更多配置见[使用说明](使用说明.md)。

## 从仓库根目录复验

对比 `samples/Migration/Before/` 下两个 `.txt` 与 `samples/Migration/After/` 的项目和程序。前者仅作文本对照，后者固定提交号和分支，避免受检出环境影响。准备好 `artifacts/packages` 中的本地候选包后执行：

```powershell
pwsh -NoProfile -File ./eng/test-migration.ps1
```

脚本在独立目录还原、核对八个包的版本与 SHA-256、编译 Release 并运行断言。法语环境下同时检查中性模板和卫星翻译。预期末行：

```text
PASS Migration: 7 modules | Hello Ada | Bonjour Ada
```

## Sources

[1] https://api.nuget.org/v3-flatcontainer/thisassembly/2.1.6/thisassembly.2.1.6.nupkg — ThisAssembly 2.1.6 (nuspec, readme.md)
[2] https://raw.githubusercontent.com/devlooped/ThisAssembly/7e7298355e1de89fb73d89514f4b982670325c18/src/ThisAssembly.Resources/CSharp.sbntxt — ThisAssembly v2.1.6: src/ThisAssembly.Resources/CSharp.sbntxt
[3] https://raw.githubusercontent.com/devlooped/ThisAssembly/7e7298355e1de89fb73d89514f4b982670325c18/src/ThisAssembly.Strings/CSharp.sbntxt — ThisAssembly v2.1.6: src/ThisAssembly.Strings/CSharp.sbntxt
[4] https://raw.githubusercontent.com/devlooped/ThisAssembly/7e7298355e1de89fb73d89514f4b982670325c18/src/ThisAssembly.Git/ThisAssembly.Git.targets — ThisAssembly v2.1.6: src/ThisAssembly.Git/ThisAssembly.Git.targets
[5] https://raw.githubusercontent.com/devlooped/ThisAssembly/7e7298355e1de89fb73d89514f4b982670325c18/src/ThisAssembly.Strings/ThisAssembly.Strings.targets — ThisAssembly v2.1.6: src/ThisAssembly.Strings/ThisAssembly.Strings.targets
[6] https://raw.githubusercontent.com/devlooped/ThisAssembly/7e7298355e1de89fb73d89514f4b982670325c18/src/ThisAssembly.Constants/CSharp.sbntxt — ThisAssembly v2.1.6: Constants template
[7] https://raw.githubusercontent.com/devlooped/ThisAssembly/7e7298355e1de89fb73d89514f4b982670325c18/src/ThisAssembly.AssemblyInfo/ThisAssembly.AssemblyInfo.targets — ThisAssembly v2.1.6: ThisAssembly.AssemblyInfo/ThisAssembly.AssemblyInfo.targets
[8] https://raw.githubusercontent.com/devlooped/ThisAssembly/7e7298355e1de89fb73d89514f4b982670325c18/src/ThisAssembly.Constants/ConstantsGenerator.cs — ThisAssembly v2.1.6: ThisAssembly.Constants/ConstantsGenerator.cs
[9] https://raw.githubusercontent.com/devlooped/ThisAssembly/7e7298355e1de89fb73d89514f4b982670325c18/src/ThisAssembly.Constants/Model.cs — ThisAssembly v2.1.6: Constants model