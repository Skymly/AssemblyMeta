# 仅显式启用时投影程序集商标

[ADR 0005](0005-visual-basic-is-a-separate-emitter.md) 把商标和其他 `Assembly*` 特性排除在当时的 VB 范围外。本次只放开 `AssemblyTrademarkAttribute`，不改语言边界，不枚举任意特性，也不替项目写特性。

## 来源与选择

读取 `GetAssemblyAttributes` 之后的 MSBuild 属性，而不是反射编译产物。既有九项始终生成，沿用 SDK 推导结果，生成器不自行补值：

| `Info` 成员 | 属性 | 对应特性 |
|---|---|---|
| Configuration | Configuration | AssemblyConfigurationAttribute |
| Company | Company | AssemblyCompanyAttribute |
| Title | AssemblyTitle | AssemblyTitleAttribute |
| Description | Description | AssemblyDescriptionAttribute |
| Product | Product | AssemblyProductAttribute |
| Copyright | Copyright | AssemblyCopyrightAttribute |
| Version | AssemblyVersion（不是 NuGet Version） | AssemblyVersionAttribute |
| InformationalVersion | InformationalVersion | AssemblyInformationalVersionAttribute |
| FileVersion | FileVersion | AssemblyFileVersionAttribute |

核对 .NET SDK 10.0.303 的 `Sdks/Microsoft.NET.Sdk/targets/Microsoft.NET.GenerateAssemblyInfo.targets` 第 32、99–100 行：`GenerateAssemblyTrademarkAttribute` 默认开启，SDK 对非空 `Trademark` 用它作为 `System.Reflection.AssemblyTrademarkAttribute` 唯一参数。这个单值字符串与 `Copyright` 同形。`NeutralResourcesLanguageAttribute` 也有 `NeutralLanguage` 来源，但描述资源回退；`AssemblyCultureAttribute` 涉及卫星程序集，不等同于中性资源语言；`AssemblyMetadataAttribute` 可重复且已有 Metadata 模块。均不在本次范围。

## 契约与兼容性

- 只有 `AssemblyMetaIncludeTrademark=true`（去掉开关首尾空白、忽略大小写）才追加 `Info.Trademark`。缺失或空值生成 `""`，不回退到公司或程序集名；不裁剪商标。`GenerateAssemblyInfo=false` 或 `GenerateAssemblyTrademarkAttribute=false` 不关闭投影，反之启用投影也不强制写特性。
- 多处赋值只看任务收到的最终 `$(Trademark)`，遵循 MSBuild 条件、导入和全局属性优先级。手写特性和 `AssemblyAttribute` 项不作为来源，重复特性由编译器处理。固定名称只发射一次；不覆盖、不自动改名。同作用域手写冲突由编译器报告（VB 忽略大小写）；可关闭开关或改名。`Metadata.Trademark` 等其他作用域互不冲突。
- 关闭时任务不编码商标，保持 AMAI v1 的 11 项（命名空间、可见性及九个值）及原源码。开启时使用 AMAI v2，在末尾追加第 12 项，包括空字符串。新版读取两种格式；旧生成器不能读扩展载荷，任务和分析器需配套升级。相同载荷复用增量输出。
- 沿用 UTF-8/Base64，避免 editorconfig 截断 `#`、分号、换行。C# 与 VB 各自按既有字符串规则转义引号、反斜杠和换行，默认在可表达时用 `const` / `Const`，公开可见性按 ADR 0003 使用 `static readonly` / `Shared ReadOnly`。
