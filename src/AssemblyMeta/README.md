# AssemblyMeta

Meta-package. Referencing it is equivalent to referencing `AssemblyMeta.AssemblyInfo`, `AssemblyMeta.Constants`, `AssemblyMeta.Project`, `AssemblyMeta.Metadata`, `AssemblyMeta.Git`, `AssemblyMeta.Resources` and `AssemblyMeta.Strings` together.

```xml
<PackageReference Include="AssemblyMeta" Version="1.3.0" PrivateAssets="all" />
```

C# projects get `static partial class AssemblyMeta`. Visual Basic projects get `Friend Partial Module AssemblyMeta` from a separate generator. It uses the project's `RootNamespace` when `$(AssemblyMetaNamespace)` is unset; an explicit blank value means the global namespace. `$(AssemblyMetaVisibility)` can be set to `public`; the default is `internal`. Eligible types are `const`, everything else is `static readonly`. Under `public` members become `static readonly` fields so callers cannot bake values into their own assembly.

---

元包。引用它等同于同时引用 `AssemblyMeta.AssemblyInfo`、`AssemblyMeta.Constants`、`AssemblyMeta.Project`、`AssemblyMeta.Metadata`、`AssemblyMeta.Git`、`AssemblyMeta.Resources` 与 `AssemblyMeta.Strings`。

C# 的生成入口是 `static partial class AssemblyMeta`。Visual Basic 是另一套生成器，根类型是 `Friend Partial Module AssemblyMeta`。未设置 `$(AssemblyMetaNamespace)` 时用项目的 `RootNamespace`；显式设成空白时在全局命名空间。`$(AssemblyMetaVisibility)` 可设为 `public`。默认 `internal`。合格类型是 `const`，其它类型是 `static readonly`。`public` 时成员改为 `static readonly`，避免调用方把值烤进程序集。

C# top-level statements need a `using` for the root namespace. File-based apps support C# only. With Roslyn 4.11+, six areas consume MSBuild payloads. Strings reads neutral resx via `AdditionalFiles`. `AM0012` warns about invalid Strings visibility. `AM0013` reports unsupported VB types or literals.

C# 顶层语句需引入根命名空间。单文件应用仅支持 C#。编译器 API 下限为 4.11.0。六个区域使用 MSBuild 载荷，Strings 通过 `AdditionalFiles` 读取中性 resx。`AM0012` 提示 Strings 可见性无效，`AM0013` 表示 VB 无法映射类型或字面量。

Keep `PrivateAssets="all"` on direct references. The meta-package forwards all seven generators to this project. A project reference does not enable generation downstream.

请在直接引用上保留 `PrivateAssets="all"`。元包把七个生成器交给本项目，下游项目引用不会启用生成。

Set `AssemblyMetaIncludeTrademark=true` to add `Info.Trademark` to the default nine members in 1.3.0. An unset trademark gives an empty string.

1.3.0 默认生成九项。设置 `AssemblyMetaIncludeTrademark=true` 可追加 `Info.Trademark`，缺值时为空字符串。
