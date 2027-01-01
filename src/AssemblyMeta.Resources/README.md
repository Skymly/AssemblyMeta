# AssemblyMeta.Resources

```bash
dotnet add package AssemblyMeta.Resources --version 1.2.1
```

C# and VB use separate generators (Roslyn 4.11+). The default namespace is `RootNamespace`. For C# top-level statements, import that namespace first. An explicit blank `AssemblyMetaNamespace` selects the global namespace.

C# 与 VB 分别使用独立生成器（Roslyn 4.11+）。默认使用 `RootNamespace`，C# 顶层语句需引入该命名空间。项目里显式留空 `AssemblyMetaNamespace` 时使用全局命名空间。

Generates `EmbeddedResource` items as `AssemblyMeta.Resources`.

```xml
<ItemGroup>
  <EmbeddedResource Include="Content/Docs/License.md" />
</ItemGroup>
```

```csharp
var text = AssemblyMeta.Resources.Content.Docs.License.Text;
var bytes = AssemblyMeta.Resources.Content.Docs.License.GetBytes();
using var stream = AssemblyMeta.Resources.Content.Docs.License.GetStream();
```

Path rules match `FileConstant`. `Text` is read as UTF-8 and cached. `GetBytes` and `GetStream` reopen the manifest resource each call; the caller disposes the stream.

`.resx` files stay out by default. `AssemblyMetaResource=false` excludes other items; `AssemblyMetaResource=true` force-includes the compiled manifest of a `.resx`.

Segments matching the enclosing type get a trailing underscore and report `AM0008`. For example `Resources/readme.txt` becomes `AssemblyMeta.Resources.Resources_.readme` and `Docs/Docs/file.txt` becomes `AssemblyMeta.Resources.Docs.Docs_.file`. Leaf names `Text`, `GetBytes`, `GetStream`, and `Manifest` at the root are renamed the same way.

---

把 `EmbeddedResource` 生成为 `AssemblyMeta.Resources`。

路径规则与 `FileConstant` 相同。`Text` 按 UTF-8 读取并缓存。`GetBytes` 和 `GetStream` 每次重新打开清单资源，调用方负责释放流。

`.resx` 默认不进入这里。`AssemblyMetaResource=false` 可排除其它项；`AssemblyMetaResource=true` 可强制纳入 `.resx` 编译后的清单项。

与外层类型同名的片段会在末尾加下划线并报告 `AM0008`。例如 `Resources/readme.txt` 是 `AssemblyMeta.Resources.Resources_.readme`，`Docs/Docs/file.txt` 是 `AssemblyMeta.Resources.Docs.Docs_.file`。叶子名 `Text`、`GetBytes`、`GetStream`，以及根上的 `Manifest`，也会改写。
