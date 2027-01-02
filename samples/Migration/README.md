# 从 ThisAssembly 2.1.6 迁移

对照 [Before 项目](Before/Migration.csproj.txt) 和 [旧调用](Before/Program.cs.txt)，再看 [After 项目](After/Migration.csproj) 和 [运行断言](After/Program.cs)。两边使用 After 中相同的 Note.txt、Strings.resx 和 Strings.fr.resx。Before 只是文本，不还原上游包，不代为接受许可。详见[七模块迁移指南](../../docs/migration.md)。

在仓库根目录，使用 global.json 指定的 SDK、PowerShell 7 和支持法语区域性的 .NET 环境。已有本地候选包时省略第一行：

```powershell
dotnet pack ./AssemblyMeta.slnx -c Release -o ./artifacts/packages
pwsh -NoProfile -File ./eng/test-migration.ps1
```

预期末行：

```text
PASS Migration: 7 modules | Hello Ada | Bonjour Ada
```

脚本用独立缓存还原元包和七个子包，检查版本及 SHA-256，再编译并运行 After。Git 提交和分支是固定测试输入，不是当前仓库信息。切换到法语后，中性常量仍是 `Hello {0}`，只有显式使用 `ResourceManager` 才读到法语卫星资源。任一断言不符，脚本失败。
