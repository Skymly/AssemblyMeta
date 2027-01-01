# AssemblyMeta.Constants

```bash
dotnet add package AssemblyMeta.Constants --version 1.3.0
```

C# and VB use separate generators (Roslyn 4.11+). The default namespace is `RootNamespace`. For C# top-level statements, import that namespace first. An explicit blank `AssemblyMetaNamespace` selects the global namespace.

C# 与 VB 分别使用独立生成器（Roslyn 4.11+）。默认使用 `RootNamespace`，C# 顶层语句需引入该命名空间。项目里显式留空 `AssemblyMetaNamespace` 时使用全局命名空间。

Generates MSBuild items as strongly-typed `AssemblyMeta.Constants`.

```xml
<ItemGroup>
  <Constant Include="Http.TimeoutSeconds" Value="30" Type="int" Comment="请求超时（秒）" />
  <Constant Include="Banner" Value="line1&#10;line2" />
  <FileConstant Include="Content/Docs/License.md" />
</ItemGroup>
```

- `Type` defaults to `string`. Newlines inside strings use raw string literals on C# 11+. Visual Basic maps the same C# aliases and joins lines with `Global.Microsoft.VisualBasic.Strings.ChrW(10)`.
- In C#, for non-`string` types, `Value` is emitted verbatim as a C# expression. VB requires a supported type and literal; `1 + 2` for `int` produces error `AM0013`.
- `FileConstant` values are project-relative forward-slash paths; `Link` wins when present. Files outside the project without a `Link` are skipped.

---

把 MSBuild 项生成为 `AssemblyMeta.Constants` 强类型常量。

- `Type` 缺省为 `string`。字符串里的换行在 C# 11+ 使用 raw string literal。Visual Basic 映射同一组 C# 别名，多行用 `Global.Microsoft.VisualBasic.Strings.ChrW(10)` 拼接。
- C# 中非 `string` 类型把 `Value` 当作 C# 表达式原样输出。VB 要求支持的类型和字面量；`int` 的值写 `1 + 2` 会报错 `AM0013`。
- `FileConstant` 的值是相对项目的正斜杠路径；有 `Link` 时用链接路径。项目外且没有 `Link` 的文件会被跳过。
