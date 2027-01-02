# AssemblyMeta.Metadata

```bash
dotnet add package AssemblyMeta.Metadata --version 1.2.1
```

C# and VB use separate generators (Roslyn 4.11+). The default namespace is `RootNamespace`. For C# top-level statements, import that namespace first. An explicit blank `AssemblyMetaNamespace` selects the global namespace.

C# 与 VB 分别使用独立生成器（Roslyn 4.11+）。默认使用 `RootNamespace`，C# 顶层语句需引入该命名空间。项目里显式留空 `AssemblyMetaNamespace` 时使用全局命名空间。

Generates `@(AssemblyMetadata)` as `AssemblyMeta.Metadata` constants.

```xml
<ItemGroup>
  <AssemblyMetadata Include="DemoKey" Value="Bar" />
</ItemGroup>
```

```csharp
var value = AssemblyMeta.Metadata.DemoKey;
```

Dots become nested types. The items are still emitted by the SDK as `AssemblyMetadataAttribute`. This package only reads — it does not add, remove or rewrite items. Hand-written `[assembly: AssemblyMetadata]` attributes in source do not appear here.

---

把 `@(AssemblyMetadata)` 生成为 `AssemblyMeta.Metadata` 常量。

点号变成嵌套类型。这些项仍由 SDK 写成 `AssemblyMetadataAttribute`。本包只读，不添加、不删除、不改写。源码里手写的 `[assembly: AssemblyMetadata]` 不会出现在这里。
