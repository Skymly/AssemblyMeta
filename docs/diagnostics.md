# AssemblyMeta 诊断索引 / Diagnostics

按 ID 或消息关键词搜索。以下均适用于 **C# 和 Visual Basic**，仅 AM0013 限 VB。级别为默认值；项目可把警告提升为错误。示例中的 `Include`、`Value` 等为项目项元数据或属性片段，不是生成代码。

- **生成器 / Roslyn**：Strings 直接读取 AdditionalFiles；其它模块读取项目属性中的载荷。载荷没有源文件坐标，请按消息中的模块、成员或属性回查项目文件及导入项，不要修改 `.g.cs` / `.g.vb`。
- **MSBuild / Tasks**：按 `EmbeddedResource` 项路径查找。任务只知道项名时不会编造项目文件行列。若同一项被多个目标修改，检查传入 `EncodeResources` 时的最终元数据。

| ID / 搜索词 | 来源 · 级别 | 触发条件与错误示例 | 修复示例 |
| --- | --- | --- | --- |
| AM0001 Duplicate name | 生成器 · 错误 | 同一成员重复，或叶子兼作父类型：`A` 和 `A.B`；VB 还会把 `Port` 和 `port` 视为同名。 | 改成 `A.Value` 和 `A.B`；VB 用 `Port` 和 `BackupPort`。 |
| AM0002 Invalid name | 生成器 · 错误 | 常量、字符串或资源名为空或分段无法映射，如 `Constant Include="Net..Port"`。 | 去掉空段：`Constant Include="Net.Port"`。 |
| AM0003 Invalid constant value | 生成器 · 错误 | 非字符串常量缺值：`<Constant Include="Port" Type="int" />`。 | 给该项加 `Value="443"`；需要空文本则改为 `Type="string"`。 |
| AM0004 Invalid AssemblyMeta payload | 生成器 · 错误 | 载荷存在但不能解码，例如手工覆盖 `AssemblyMeta_ConstantsPayload=@@@`。缺载荷不触发。 | 删除覆盖项，清理项目的 `obj` 后重新生成，让对应任务写入载荷。 |
| AM0005 Invalid namespace | 生成器 · 警告 | `AssemblyMetaNamespace=1Bad` 非法，回退到全局。 | 设置 `<AssemblyMetaNamespace>Demo.App</AssemblyMetaNamespace>`。 |
| AM0006 Git information unavailable | 生成器 · 警告 | 已执行查询但无提交号，例如在没有 `.git` 的源码副本中启用查询。 | 在有提交的仓库检出项目，设置 `EnableSourceControlManagerQueries=true`，确认 `git rev-parse HEAD` 成功。 |
| AM0007 Skipped non-string entry | 生成器 · 警告 | 定位到被跳过的 `data` 元素名。中性 resx 含非字符串 `type` 或非空 `mimetype`，如 `<data name="Count" type="System.Int32"><value>3</value></data>`。 | 需要文本时用 `<data name="Count"><value>3</value></data>`；二进制资源不要伪装成字符串，可单独放入 `AssemblyMetaStrings="false"` 的文件。 |
| AM0008 Adjusted name | 生成器 · 警告 | 与外层类型或资源保留名冲突，被加后缀 `_`，如 `Strings.resx` 键 `Strings` 或资源 `Text.txt`。 | 键改为 `Caption`，文件改为 `Intro.txt`。资源还要避开根 `Manifest`、叶子 `GetBytes` 和 `GetStream`。 |
| AM0009 Embedded resource skipped | MSBuild · 警告 | `EmbeddedResource` 到达任务时 `ManifestResourceName`、`LogicalName` 均为空，例如在 `PrepareResourceNames` 后才加入 `Note.txt`。 | 提前加入资源，或指定实际清单名：`<EmbeddedResource Include="Note.txt" LogicalName="Demo.Note.txt" />`。任务优先采用 `LogicalName`，空时再读 `ManifestResourceName`。 |
| AM0010 Embedded resource skipped | MSBuild · 警告 | Resources 无法把路径映射到成员，如项目外 `/shared/Note.txt` 没有 `Link`。 | 在该 `EmbeddedResource` 上设置 `Link="Docs/Note.txt"`。 |
| AM0010 String resource skipped / Invalid key | 生成器 · 警告 | Strings 收到没有 `Link` 的项目外 `/shared/Strings.resx`，或键只有分隔符，如 `___`。 | 给前者设置 `Link="UI/Strings.resx"`；后者改为 `Menu_Open`。无效键的行列指向对应的 data 元素。 |
| AM0011 Cannot read / parse resx | 生成器 · 错误 | 文件不可读、为空或 XML 不合法，如 `<root><data name="Hello"><value>hi</value></bad></root>`。 | 检查文件路径和权限；空文件至少写 `<root/>`；示例中把 `</bad>` 改为 `</data>`。XML 解析器提供坐标时定位到检测错误的位置，起因也可能在前一行。空文件或读取失败时只在消息中给出文件路径，不标注行列。 |
| AM0012 Unrecognized AssemblyMetaVisibility | Strings 生成器 · 警告 | `AssemblyMetaVisibility=private` 无法识别，回退到 `internal`。 | 改为 `internal`（VB 为 `Friend`）或 `public`。 |
| AM0013 Type cannot be written in Visual Basic | 生成器 · 错误 · **仅 VB** | 类型不在映射表内（如 `Guid`），或值不是可转换的字面量，如 `Type="int" Value="1 + 2"`。 | 标识符可用 `Type="string"` 保存文本；数值先求值，写 `Type="int" Value="3"`。小数点后必须有数字，如把 `1.f` 改为 `1.0f`。 |
| AM0014 Payload limit | MSBuild · 错误 | 字段超过 100000 个，或单字段超过 16000000 个 UTF-8 字节。 | 减少输入项或缩短值。没有命名诊断时，单个 V2 常量载荷最多包含 24999 项。 |

## 没有 AM 编号的 MSBuild 消息

- **Unrecognized AssemblyMetaVisibility**（警告）：非 Strings 模块在编码时也会检查可见性。把 `private` 改为 `internal` 或 `public`。这条任务警告没有 AM0012 编号；组合引用可能同时看到两路消息。
- **任务异常**（错误）：任务通过 `LogErrorFromException` 转发底层异常，并非另一组 AM 编号。例如任务读取文件遇到访问拒绝时，按异常中的路径检查执行账户的读取权限，修正后重试。SDK 自身的资源处理错误也可能先于生成器出现。

以上是消费项目的诊断；仓库打包目标中检查生成器、Core、Tasks 输出是否存在的 `Error` 属于维护者检查，不随消费项目运行。
