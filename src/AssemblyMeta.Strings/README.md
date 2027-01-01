# AssemblyMeta.Strings

```bash
dotnet add package AssemblyMeta.Strings --version 1.3.0
```

C# and VB use separate generators (Roslyn 4.11+). The default namespace is `RootNamespace`. For C# top-level statements, import that namespace first. An explicit blank `AssemblyMetaNamespace` selects the global namespace.

C# 与 VB 分别使用独立生成器（Roslyn 4.11+）。默认使用 `RootNamespace`，C# 顶层语句需引入该命名空间。项目里显式留空 `AssemblyMetaNamespace` 时使用全局命名空间。

Generates neutral `.resx` files as `AssemblyMeta.Strings` compile-time constants. Under the default `internal` they can be used in attribute arguments; with `AssemblyMetaVisibility=public` members become `static readonly`.

Create `Strings.resx` in the project root. With SDK defaults, do not add another `EmbeddedResource Include` (NETSDK1022).

```xml
<root>
  <data name="Hello"><value>Hello {0}</value></data>
  <data name="Shopping_OutOfStock"><value>Empty</value></data>
</root>
```

```csharp
var hello = AssemblyMeta.Strings.Hello;
var stock = AssemblyMeta.Strings.Shopping.OutOfStock;
```

The SDK collects `**/*.resx` into `EmbeddedResource` by default. Satellite files like `Strings.fr.resx` do not participate. `_` and `.` in keys both become nested types. Trailing `Strings` path segments are stripped. Keys from `Strings.resx` at the root and `Strings/Strings.resx` hang directly under `AssemblyMeta.Strings`; `Hello` in `UI/Strings.resx` becomes `AssemblyMeta.Strings.UI.Hello`. Segments matching the enclosing type get a trailing underscore and report `AM0008` — key `Strings` becomes `Strings_`.

Values containing `{0}` remain plain string constants. Non-string entries are skipped with `AM0007`. Invalid keys report `AM0010`. `AssemblyMetaStrings=false` excludes a file.

---

把中性 `.resx` 生成为 `AssemblyMeta.Strings` 编译期常量。默认 `internal` 时可以写进特性参数；`AssemblyMetaVisibility=public` 时成员是 `static readonly`。

上例在项目根目录的 `Strings.resx` 中定义 `Hello` 和 `Shopping_OutOfStock`。不要重复 `Include`，否则会触发 NETSDK1022。SDK 默认会把 `**/*.resx` 收进 `EmbeddedResource`。`Strings.fr.resx` 这类卫星文件不参与生成。键名里的 `_` 和 `.` 都会变成嵌套类型。路径末尾连续的 `Strings` 段都会去掉。根上的 `Strings.resx` 和 `Strings/Strings.resx` 的键直接挂在 `AssemblyMeta.Strings` 下。`UI/Strings.resx` 的 `Hello` 是 `AssemblyMeta.Strings.UI.Hello`。与外层类型同名的片段在末尾加下划线并报告 `AM0008`，键 `Strings` 是 `Strings_`。

带 `{0}` 的值仍然是字符串常量。非字符串项会跳过并报告 `AM0007`。无效键报告 `AM0010`。`AssemblyMetaStrings=false` 可排除某个文件。

The generator reads `AdditionalFiles` directly. `AM0011` reports unreadable or malformed files. `AM0012` warns that visibility fell back to `internal`.

生成器直接读取 `AdditionalFiles`。无法读取或解析时报告 `AM0011`。可见性无效时警告 `AM0012` 并回退到 `internal`。
