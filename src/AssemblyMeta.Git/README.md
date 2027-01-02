# AssemblyMeta.Git

```bash
dotnet add package AssemblyMeta.Git --version 1.3.0
```

C# and VB use separate generators (Roslyn 4.11+). The default namespace is `RootNamespace`. For C# top-level statements, import that namespace first. An explicit blank `AssemblyMetaNamespace` selects the global namespace.

C# 与 VB 分别使用独立生成器（Roslyn 4.11+）。默认使用 `RootNamespace`，C# 顶层语句需引入该命名空间。项目里显式留空 `AssemblyMetaNamespace` 时使用全局命名空间。

Generates the current repository's git information as `AssemblyMeta.Git` constants.

- `Commit`: taken verbatim from `RepositoryCommit` when set, otherwise SourceLink's `SourceRevisionId`
- `Sha`: taken verbatim from `RepositorySha` when set, otherwise the first 9 characters of `Commit`, or the full length when shorter
- `Root`: repository root with forward slashes, ending in a slash when non-empty
- `Url`: only filled when `PublishRepositoryUrl=true` or `RepositoryUrl` is already set
- `Branch`: taken verbatim from `RepositoryBranch` when set, otherwise CI environment variables win; pull requests are recorded as `pr` plus the number. Falls back to SourceLink without CI. Only when queries are on and there is still no branch does it read `.git/HEAD` under the repository root

.NET 8+ SDK ships SourceLink built in — no `Microsoft.SourceLink.*` reference needed.

Design-time builds do not query by default (`EnableSourceControlManagerQueries` is written as `false` when unset) and all five constants are `[pending build]`. Set the property explicitly to `true` to fill them during design-time builds too.

Downstream targets can depend on `InitializeGitInformation` and read the same-named MSBuild properties: `RepositoryCommit`, `RepositorySha`, `RepositoryRoot`, `RepositoryUrl`, `RepositoryBranch`.

Branch sources: GitHub Actions, Azure DevOps, GitLab, AppVeyor, TeamCity, Travis CI, CircleCI, Jenkins and Buddy.

---

把当前仓库的 Git 信息生成为 `AssemblyMeta.Git` 常量。

- `Commit`：`RepositoryCommit` 已有值时原样采用，否则是 SourceLink 的 `SourceRevisionId`
- `Sha`：`RepositorySha` 已有值时原样采用，否则是 `Commit` 的前 9 位；不足 9 位时用全长
- `Root`：仓库根目录，正斜杠，非空时以斜杠结尾
- `Url`：仅当 `PublishRepositoryUrl=true`，或已经设置 `RepositoryUrl` 时填充
- `Branch`：`RepositoryBranch` 已有值时原样采用，否则 CI 环境变量优先；拉取请求记为 `pr` 加编号。没有 CI 时回落到 SourceLink。查询已打开且仍没有分支时，才读仓库根上的 `.git/HEAD`

.NET 8+ SDK 已内置 SourceLink，不必再引用 `Microsoft.SourceLink.*`。

设计时构建默认不查询（`EnableSourceControlManagerQueries` 为空时会被写成 `false`），五个常量都是 `[pending build]`。要在设计时也填充，把该属性显式设为 `true`。

下游 targets 可以依赖 `InitializeGitInformation`，读取同名 MSBuild 属性：`RepositoryCommit`、`RepositorySha`、`RepositoryRoot`、`RepositoryUrl`、`RepositoryBranch`。

分支来源：GitHub Actions、Azure DevOps、GitLab、AppVeyor、TeamCity、Travis CI、CircleCI、Jenkins，以及 Buddy。

The default `Git.Root` includes the checkout path. Set `AssemblyMetaGitEmitRoot=false` for an empty generated root without changing the SDK repository path. With no override or CI branch, local detached HEAD yields an empty branch.

显式指定的 `RepositoryBranch` 优先于 CI 环境变量，最后才读取本地 Git。无覆盖且没有 CI 分支变量时，本地 detached HEAD 的 `Git.Branch` 返回空字符串 `""`，提交号仍由 `Git.Commit` 提供。

默认的 `Git.Root` 包含检出目录的绝对路径。要让不同目录的生成结果一致，请固定 `RepositoryRoot`，或设 `EnableSourceControlManagerQueries=false` 关闭查询并使用占位值。也可设置 `AssemblyMetaGitEmitRoot=false`，仅将查询开启时生成的 `Git.Root` 置为空字符串。默认值为 `true`，不影响 SDK 的 `RepositoryRoot` 或其他 Git 字段。
