# AssemblyMeta.Project

```bash
dotnet add package AssemblyMeta.Project --version 1.3.0
```

C# and VB use separate generators (Roslyn 4.11+). The default namespace is `RootNamespace`. For C# top-level statements, import that namespace first. An explicit blank `AssemblyMetaNamespace` selects the global namespace.

C# 与 VB 分别使用独立生成器（Roslyn 4.11+）。默认使用 `RootNamespace`，C# 顶层语句需引入该命名空间。项目里显式留空 `AssemblyMetaNamespace` 时使用全局命名空间。

Generates opt-in MSBuild properties as `AssemblyMeta.Project` constants.

```xml
<PropertyGroup>
  <Foo>Bar</Foo>
  <ProjectProperty>Foo;Configuration</ProjectProperty>
</PropertyGroup>
<ItemGroup>
  <ProjectProperty Include="Company" Comment="公司名称" />
</ItemGroup>
```

```csharp
var company = AssemblyMeta.Project.Company;
var foo = AssemblyMeta.Project.Foo;
```

`$(ProjectProperty)` is split on semicolons; file-based apps can write `#:property ProjectProperty=Foo`.

The defaults also include `AssemblyName`, `RootNamespace`, `TargetFrameworkIdentifier`, `TargetFrameworkMoniker`, `TargetFrameworkVersion`, `RuntimeIdentifier` and `RuntimeIdentifiers`. Identifier, Moniker and Version together form the target framework identity. Remove unwanted entries with `<ProjectProperty Remove="..." />`. Name `TargetFramework` explicitly for the short framework name.

Dots become nested types. An empty comment produces "Project property {name}. / 项目属性 {名称}。".

---

把 opt-in 的 MSBuild 属性生成为 `AssemblyMeta.Project` 常量。

`$(ProjectProperty)` 按分号拆分，file-based apps 可以写 `#:property ProjectProperty=Foo`。

默认还会带上 `AssemblyName`、`RootNamespace`、`TargetFrameworkIdentifier`、`TargetFrameworkMoniker`、`TargetFrameworkVersion`、`RuntimeIdentifier`、`RuntimeIdentifiers`。其中标识符、Moniker 和版本构成目标框架标识。不需要的用 `<ProjectProperty Remove="..." />` 去掉。要目标框架短名就再点名 `TargetFramework`。

点号会变成嵌套类型。空注释会生成 "Project property {name}. / 项目属性 {名称}。"。
