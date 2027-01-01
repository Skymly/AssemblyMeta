# 变更记录

## 1.3.0

- 同步 1.2.1 的字面量、资源、命名、载荷上限、增量读取和排序修复。无效 resx 键定位到对应的 data 元素。
- 新增 `AssemblyMetaGitEmitRoot=false`，仅省略生成的根路径。本地 detached HEAD 且没有分支覆盖或 CI 变量时，`Git.Branch` 返回空字符串。
- 打包前检查发行说明标题。布局测试导出的同一套八包用于示例、片段和发行流程。
- 修复中性 resx、自定义清单名和资源名遮蔽，保留 Strings 路径和属性中的井号。
- 按直接引用筛选生成器。兼容 C# 7.3 和精简 VB 运行库，控制字符可用于内部字符串常量。
- 通过 `AssemblyMetaIncludeTrademark=true` 显式生成 `AssemblyMeta.Info.Trademark`，默认仍是九个字段。
- 增加 ThisAssembly 迁移对照、可运行样例、诊断索引与增量性能基准。
- 修复 VB 有符号最小值和十六进制后缀处理；越界值和非法分隔符报告 `AM0013`，不影响其他成员。
- 包测试不再复用可能占用临时任务 DLL 和输出管道的 MSBuild 节点。验证时隔离双语消费者和样例缓存。

## 1.2.1

- 固定无冲突成员的输出顺序。改进同名常量、VB 标识符、resx 键位置和超大载荷的诊断。排除的 resx 不再读取正文。
- 修复中性 resx、自定义清单名和资源名遮蔽，保留 Strings 路径和属性中的井号。
- 按直接引用筛选生成器。兼容 C# 7.3 和精简 VB 运行库，控制字符可用于内部字符串常量。
- VB 保留中文双引号并限定控制字符常量的名称，避免同名成员改写字符串。C# 转义普通字符串中的 U+2028 和 U+2029。
- VB 数值检查覆盖指数、范围、后缀和十六进制。非法输入报告 `AM0013` 并跳过该项。Resources 支持 `Option Strict On` 与两种 `Option Infer` 设置。
- 验证只消费通过布局测试的本地八包，核对还原来源与 SHA-256，编译运行文档片段。布局测试的打包子进程关闭 MSBuild 节点复用。

## 1.2.0

- Visual Basic 项目引用现有七个子包后，能编译并读到与 C# 相同的七块值。VB 生成器标了 `LanguageNames.VisualBasic`，程序集放在 `analyzers/dotnet/roslyn4.11/vb`，旁边有 `AssemblyMeta.Core.dll`。`analyzers/dotnet/roslyn4.11/cs` 仍只有 C# 生成器。C# 生成源码不变。`SourceEmission.Emit` 仍只服务 C#。
- 根类型是 `Friend Partial Module AssemblyMeta`（`AssemblyMetaVisibility=public` 时为 `Public`）。嵌套类型是 `Class`，成员 `Shared`。`Const` 与 `Shared ReadOnly` 的选用和 C# 的 `const` / `static readonly` 相同。
- `Type` 仍写 C# 别名。VB 只映射能做常量的那一组，例如 `int` 写成 `Integer`，`float` 写成 `Single`。映射表以外，或值无法写成 VB 字面量时，报告 `AM0013` 并跳过，不写出非法源码。多行值用 `"line1" & vbLf & "line2"`，与 C# 11+ raw string 一样把回车折成换行。关键字用方括号。只差大小写的名字在 VB 里报告 `AM0001`。
- 生成文件是 `.g.vb`，不写 `Imports`，在 `Option Strict On` 下编译。不做 F#，也不做 file-based VB。

## 1.1.0

八个包已于 2026-10-27 发布到 nuget.org。

- `AssemblyMeta.Strings` 的 resx 改经 `AdditionalFiles` 由生成器直读：IDE 里保存 resx 后生成物即时刷新。`EncodeStrings` 任务与 `AssemblyMeta_StringsPayload` 移除，Strings 包不再带 `tasks/`。
- `AM0007`、`AM0010`、`AM0011` 改由生成器报告并带文件位置；`AM0011` 收窄为无法读取或解析。新增 `AM0012`：无法识别的 `AssemblyMetaVisibility`（仅 Strings）。生成物成员不变。

## 1.0.0-preview

预发布。八个 `1.0.0-preview` 包已于 2026-10-23 发布到 nuget.org。稳定版 `1.0.0` 已于 2026-10-24 发布。

### 包

- 元包 `AssemblyMeta` 聚合 `AssemblyMeta.AssemblyInfo`、`AssemblyMeta.Constants`、`AssemblyMeta.Project`、`AssemblyMeta.Metadata`、`AssemblyMeta.Git`、`AssemblyMeta.Resources`、`AssemblyMeta.Strings`。
- 七个子包包含 `analyzers/dotnet/roslyn4.11/cs`、`tasks/netstandard2.0`、`buildTransitive`。元包只聚合这七个依赖。
- 没有包图标，没有符号包。许可是 MIT。没有赞助检查、维护费或遥测。

### 生成物

- 未设置 `AssemblyMetaNamespace` 时，根类放在 `$(RootNamespace)`。显式设成空白时仍在全局命名空间。`AssemblyMetaVisibility` 可改为 `public`。默认可见性是 `internal`。
- `internal` 时，合格类型是 `const`，其它类型是 `static readonly`。`public` 时这些成员改为 `static readonly` 字段。
- 只生成 C#。
- `AssemblyMeta.Info` 固定九个字符串：`Configuration`、`Company`、`Title`、`Description`、`Product`、`Copyright`、`Version`、`InformationalVersion`、`FileVersion`。生成器不把空字符串改成程序集名。不生成商标。`GenerateAssemblyInfo=false` 时这九个成员仍会生成。
- `Constant` 与 `FileConstant` 挂在 `AssemblyMeta.Constants`。点号变成嵌套类型。
- 项目属性挂在 `AssemblyMeta.Project`。默认含目标框架标识的标识符、Moniker 和版本。目标框架短名要另外点名 `TargetFramework`。
- `AssemblyMetadata` 项挂在 `AssemblyMeta.Metadata`。
- `AssemblyMeta.Git` 有 `Commit`、`Sha`、`Root`、`Url`、`Branch`。查询关闭时，五个生成值是 `[pending build]`。写回 `RepositoryCommit`、`RepositorySha`、`RepositoryRoot`、`RepositoryUrl`、`RepositoryBranch` 的仍是解析结果，不把占位符写进去。
- 嵌入资源挂在 `AssemblyMeta.Resources`，提供 `Text`、`GetBytes`、`GetStream`。
- 中性 resx 挂在 `AssemblyMeta.Strings`，是编译期常量。占位符留在字面量里。卫星 resx 不参与。

### 诊断

`AM0001` 到 `AM0011`。含义见 `docs/契约.md`。

### 编译器

调用方需要能提供增量生成器的编译器。本仓库写下的编译器 API 下限是 4.11.0。SDK 10.0.303 是验证环境。编译期不另做版本检查。

## 1.0.0

首个稳定版，已于 2026-10-24 发布到 nuget.org。包版本来自 `Directory.Build.props` 的 `AssemblyMetaPackageVersion`。元包 `AssemblyMeta` 聚合 `AssemblyMeta.AssemblyInfo`、`AssemblyMeta.Constants`、`AssemblyMeta.Project`、`AssemblyMeta.Metadata`、`AssemblyMeta.Git`、`AssemblyMeta.Resources`、`AssemblyMeta.Strings` 七个子包。

- 行为与 `1.0.0-preview` 相同：生成器在 `analyzers/dotnet/roslyn4.11/cs`，任务在 `tasks/netstandard2.0`，props/targets 在 `buildTransitive`。
- 包内 DLL 版本与包版本一致，携带嵌入式 PDB 与 SourceLink。
- 许可 MIT。没有包图标，没有符号包。没有赞助检查、维护费或遥测。
- 诊断 AM0001–AM0011 为英中双语，仓库提供中英文 README。
