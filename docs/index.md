# AssemblyMeta

把项目和程序集元信息在编译期生成为强类型常量。C# 和 Visual Basic 由独立的生成器分别生成 `static partial class AssemblyMeta` 和 `Friend Partial Module AssemblyMeta`。未设置命名空间时放在项目的 `RootNamespace` 里；显式设成空白时在全局命名空间。

| 包 | 生成结果 |
|---|---|
| `AssemblyMeta.AssemblyInfo` | `AssemblyMeta.Info` |
| `AssemblyMeta.Constants` | `AssemblyMeta.Constants` |
| `AssemblyMeta.Project` | `AssemblyMeta.Project` |
| `AssemblyMeta.Metadata` | `AssemblyMeta.Metadata` |
| `AssemblyMeta.Git` | `AssemblyMeta.Git` |
| `AssemblyMeta.Resources` | `AssemblyMeta.Resources`，成员为 `Text`、`GetBytes`、`GetStream` |
| `AssemblyMeta.Strings` | `AssemblyMeta.Strings`，来自中性 resx 的编译期常量 |

元包 `AssemblyMeta` 一次引用上面全部子包。安装和各块的写法见[使用说明](使用说明.md)，数据通道见[架构](架构.md)。

## 使用已验证的本地包源运行 1.2.1 示例

在空目录里任选一种语言。把下面的项目文件保存为 `QuickStart.csproj` 或 `QuickStart.vbproj`，再放入对应的程序文件。每个项目单独使用一个目录。示例关闭 Git 查询，放在仓库外也能运行。

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <EnableSourceControlManagerQueries>false</EnableSourceControlManagerQueries>
    <OptionStrict>On</OptionStrict>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="AssemblyMeta" Version="1.2.1" PrivateAssets="all" />
    <Constant Include="Http.TimeoutSeconds" Type="int" Value="30" />
  </ItemGroup>
</Project>
```

### C# 的 Program.cs

```csharp
using System;
using QuickStart;

var version = AssemblyMeta.Info.Version;
var timeout = TimeSpan.FromSeconds(AssemblyMeta.Constants.Http.TimeoutSeconds);
Console.WriteLine($"{version} {timeout}");
```

### Visual Basic 的 Program.vb

```vb
Module Program
    Sub Main()
        Dim version As String = AssemblyMeta.Info.Version
        Dim timeout As System.TimeSpan = System.TimeSpan.FromSeconds(AssemblyMeta.Constants.Http.TimeoutSeconds)
        System.Console.WriteLine($"{version} {timeout}")
    End Sub
End Module
```

在项目目录执行 `dotnet run -c Release`，预期输出 `1.0.0.0 00:00:30`。第一项取自示例项目的 `AssemblyVersion`，第二项来自项目文件里定义的整数常量。

默认生成位置由 `RootNamespace` 决定。本例使用 SDK 从项目名推导的 `QuickStart`。C# 顶层语句需要 `using QuickStart;`，换项目时要同步改名。VB 的模块已在项目根命名空间内，直接访问 `AssemblyMeta` 即可。若要使用全局命名空间，在项目文件的 `PropertyGroup` 中显式写 `<AssemblyMetaNamespace></AssemblyMetaNamespace>`，并移除示例中多余的 `using QuickStart;`。
