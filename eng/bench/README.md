# AssemblyMeta C# 生成器基准

在 B 仓库根目录用 PowerShell 7 运行。单树 Release：`pwsh -NoProfile -File ./eng/bench/run.ps1`。加 `-Smoke` 仅检查流程。所有构建及结果位于 B 的 `artifacts/B4build/<时间戳>/`，无需改项目或版本。

## A/B

先按已保存的 A 快照还原完整源码、根配置和 global.json 到 `artifacts/A-source`，确认是独立副本。只替换该副本的基准文件，不复制 bin/obj。以下从 B 根目录执行：

```powershell
$dest = './artifacts/A-source/eng/bench'
New-Item -ItemType Directory -Force $dest | Out-Null
Copy-Item ./eng/bench/Program.cs, ./eng/bench/AssemblyMeta.Bench.csproj, ./eng/bench/run.ps1, ./eng/bench/README.md -Destination $dest -Force
pwsh -NoProfile -File ./eng/bench/run.ps1 -Baseline ./artifacts/A-source
```

Windows 本机如需固定核心，用下列命令代替最后一行（掩码仅为本机示例）：

```powershell
pwsh -NoProfile -Command '[Diagnostics.Process]::GetCurrentProcess().ProcessorAffinity=0xff00; ./eng/bench/run.ps1 -Baseline ./artifacts/A-source'
```

两树分别选 SDK、核验基准文件 SHA256、隔离编译后串行启动独立进程；比较前检查运行时、Roslyn、核数、亲和性和规模。保持机器、电源模式、环境变量及缓存条件一致，暂停并发构建和源码修改。保留快照标识和目录；建议交替附加 `-Reverse` 复跑，排查顺序效应。`results.md` 为可读表，`A.json`、`B.json` 含环境、输入字符数、输出字符数、每次原始值与中位数，`comparison.json` 为相对 A 的时间变化百分比、分配字节差。正数表示增加。明显退化先核对产出和样本离散程度，反序复现后结合分配变化、相关生成路径的单变量对照说明原因；不能确认则标待查，不设跨平台阈值。

## 口径

- C# 12，种子 130。七模块分别首次生成（固定小载荷见 Program.cs，Strings 一项）；Constants 32 项无变化、仅 Key16 值交替追加/撤销 X；大量 Constants 和一个中性 resx 各 5000 项（smoke 64）。resx 通过内存 AdditionalText 提供。
- 每例先独立校验基准输出，再预热 10 次、采样 51 次（smoke 2/3）。首次和大输入每次用未跑过的驱动，不是进程冷启动。增量从已运行驱动继续，保留每次返回的驱动，共用同一 compilation。逐次断言唯一生成源、无诊断/异常、全文符合预期、跟踪输出步骤分别为 New / Cached / Modified。小载荷检查代表值，批量和增量检查所有常量名、值和数量。
- 仅包围启用步骤跟踪的 RunGenerators；不含输入生成、驱动创建/更新、结果读取与校验。Stopwatch 计微秒，GC.GetTotalAllocatedBytes(true) 前后差为进程级托管分配（含其他线程，非存活内存或峰值），分别取中位数。不能与旧版包含准备阶段的数字直接比较。
