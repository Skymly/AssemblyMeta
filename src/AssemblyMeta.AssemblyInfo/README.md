# AssemblyMeta.AssemblyInfo

```bash
dotnet add package AssemblyMeta.AssemblyInfo --version 1.3.0
```

C# and VB use separate generators (Roslyn 4.11+). The default namespace is `RootNamespace`. For C# top-level statements, import that namespace first. An explicit blank `AssemblyMetaNamespace` selects the global namespace.

C# 与 VB 分别使用独立生成器（Roslyn 4.11+）。默认使用 `RootNamespace`，C# 顶层语句需引入该命名空间。项目里显式留空 `AssemblyMetaNamespace` 时使用全局命名空间。

Projects nine SDK properties into `AssemblyMeta.Info` by default. To add a tenth member in C# or Visual Basic:

```xml
<PropertyGroup>
  <AssemblyMetaIncludeTrademark>true</AssemblyMetaIncludeTrademark>
  <Trademark>Example™</Trademark>
</PropertyGroup>
```

```csharp
var version = AssemblyMeta.Info.Version;
var mark = AssemblyMeta.Info.Trademark;
```

```vb
Dim mark As String = AssemblyMeta.Info.Trademark
```

| Member / 成员 | MSBuild property / 属性 |
|---|---|
| Configuration | Configuration |
| Company | Company |
| Title | AssemblyTitle |
| Description | Description |
| Product | Product |
| Copyright | Copyright |
| Version | AssemblyVersion (not NuGet `Version`) |
| InformationalVersion | InformationalVersion |
| FileVersion | FileVersion |
| Trademark (opt-in / 显式启用) | Trademark |

The first nine members are always emitted. The SDK may default `Authors` to the assembly name, `Company` to `Authors`, and `AssemblyTitle` and `Product` to the assembly name. The generator does not supply defaults; missing `Description` and `Copyright` remain empty.

Only `AssemblyMetaIncludeTrademark=true` adds `Info.Trademark`, even when `Trademark` is already set. Missing or empty means `""` when enabled. The final evaluated property wins; manual attributes and `AssemblyAttribute` items are ignored. The projection is independent of `GenerateAssemblyInfo` and `GenerateAssemblyTrademarkAttribute`. It does not write attributes. Quotes, line breaks and `#;` are escaped for transport and code generation. Name conflicts are compiler errors (case-insensitive in VB); rename the conflicting member or disable the option. Public visibility uses read-only fields rather than inlined constants.

---

默认生成表中前九项。`Version` 取 `AssemblyVersion`，不是 NuGet `Version`。SDK 可将空的 `Authors` 设成程序集名、`Company` 设成 `Authors`、`AssemblyTitle` 和 `Product` 设成程序集名。生成器不自行补值，未设置的 `Description` 和 `Copyright` 仍是空字符串。

仅设置 `Trademark` 不新增成员；按上例设置 `AssemblyMetaIncludeTrademark=true` 后，`Info.Trademark` 取 MSBuild 最终属性值，缺失或为空时生成 `""`。不读取手写特性或 `AssemblyAttribute` 项，不写入特性。关闭 `GenerateAssemblyInfo` 或 `GenerateAssemblyTrademarkAttribute` 不影响投影。引号、换行和 `#;` 通过编码与语言转义保留。重名由编译器报错（VB 忽略大小写），请改名或关闭开关。公开可见性使用只读字段而非内联常量。
