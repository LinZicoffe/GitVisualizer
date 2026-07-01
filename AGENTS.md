# Repository Guidelines

> 面向 AI 助手的项目快速指引。权威约束与坑点全集见 [`CLAUDE.md`](CLAUDE.md)，功能/路线图见 [`README.md`](README.md)。

## Project Structure & Module Organization

```
git可视化/                          # 主项目（RootNamespace: GitVisualizer）
├── App.xaml(.cs)                  # DI 容器 + 全局 Converter（Bool2Vis 等）
├── MainWindow.xaml(.cs)           # FluentWindow 三栏布局
├── Models/                        # 不可变 record 风格数据模型
│   ├── RepositoryInfo.cs, CommitModel.cs, BranchModel.cs, TagModel.cs, ...
│   └── GitHubModels.cs            # GitHubUser / GitHubRepository / CreateRepositoryRequest
├── Services/                      # IGitService / IDialogService / IGitHubService / ICredentialStore
│   ├── LibGit2GitService.cs       # partial 主文件（构造/_repoLock/签名/Close/Clone）
│   ├── LibGit2GitService.Status.cs|History.cs|Diff.cs|Network.cs|Misc.cs
│   ├── IRefreshCoordinator.cs     # 子 VM 刷新协调接口（解耦 MainViewModel）
│   ├── IRemoteOperationsService.cs / RemoteOperationsService.cs  # 远程操作（从 MainVM 抽出）
│   ├── GitHubService.cs, DialogService.cs, GitServiceException.cs, ...
│   └── GitHubBrowserWindow.xaml(.cs), RemoteManagementWindow.xaml(.cs)
├── Messages/                      # WeakReferenceMessenger 消息（CommitSelected / OpenRemoteManager）
├── ViewModels/                    # MainVM + 子 VM（Sidebar/History/Changes/CommitDetail/GitHubLogin）
├── Views/                         # XAML 视图 + code-behind
├── Controls/                      # CommitGraphControl（FrameworkElement 自绘）
└── Helpers/                       # CommitGraphBuilder / Converters / Humanizer / UrlHelper

GitVisualizer.Tests/               # xUnit 测试（⚠️ 未加入 .sln）
├── CommitGraphBuilderTests.cs     # Lane 分配算法
├── UrlHelperTests.cs              # URL 安全校验 / 脱敏
└── PushForceBehaviorTests.cs      # Push force 语义回归
```

## Build, Test, and Development Commands

```bash
# 构建
dotnet build git可视化.sln
dotnet build git可视化.sln -c Release

# 运行
dotnet run --project git可视化/git可视化.csproj

# 测试（必须显式指定测试项目 csproj）
dotnet test GitVisualizer.Tests/GitVisualizer.Tests.csproj

# 强制全新构建 + 测试
dotnet build GitVisualizer.Tests/GitVisualizer.Tests.csproj --no-incremental
dotnet test GitVisualizer.Tests/GitVisualizer.Tests.csproj
```

**坑点：** `dotnet test git可视化.sln` 不会运行测试（测试项目未在 .sln 中）。`--no-incremental` 只能用于 `build`，不能用于 `test`。

当前测试：44 通过 / 0 失败（7 CommitGraphBuilder + 18 UrlHelper + 2 PushForceBehavior + 参数化衍生）。

## Coding Style & Naming Conventions

- **命名空间**：统一 `GitVisualizer.*`，与目录对齐（`Services/` → `GitVisualizer.Services`）。
- **注释/文档**：简体中文。
- **MVVM**：VM 继承 `ObservableObject`（`partial class`）；属性用 `[ObservableProperty]`；命令用 `[RelayCommand] private async Task XxxAsync()`。
- **XAML**：Converter 统一在 `App.xaml` 注册为资源，View 中 `{StaticResource Key}` 引用，禁止重复声明。常用键：`Bool2Vis`。
- **对话框**：优先 XAML + partial code-behind，弃用 `FrameworkElementFactory`。
- **无 `await` 不写 `async`**：纯同步方法返回 `Task.CompletedTask` 的同步形式。

## Testing Guidelines

- **框架**：xUnit（`[Fact]` / `[Theory]`），测试项目 `GitVisualizer.Tests`（net8.0-windows）。
- **运行**：`dotnet test GitVisualizer.Tests/GitVisualizer.Tests.csproj`。
- **约定**：测试文件与对应被测模块命名一致（如 `UrlHelperTests.cs` ↔ `UrlHelper.cs`）。
- 破坏性操作（Push force、URL 安全）必须有回归测试守护。

## Commit & Pull Request Guidelines

- **Commit message**：`<type>: <中文描述>`，type ∈ `{feat, fix, refactor, docs, chore}`；多类变更用 body 分区。
- **未经用户明确要求，禁止 `git commit` / `push` / 分支操作。**

## Architecture Overview

| 接口 | 职责 |
|---|---|
| `IGitService` | 本地 Git 操作（partial 实现，`IDisposable`，单例） |
| `IDialogService` | 对话框（Confirm / ConfirmDanger / Inform / Error / Prompt） |
| `IGitHubService` | GitHub REST API（`IDisposable`） |
| `ICredentialStore` | PAT 凭据存储（线程安全） |
| `IRefreshCoordinator` | 子 VM → 主 VM 刷新协调（含 `CancellationToken`） |
| `IRemoteOperationsService` | Fetch/Pull/Push/远程管理/GitHub 浏览（从 MainVM 抽出） |

**关键约束速查：**

1. `_repo` 访问必须 `lock (_repoLock)`（libgit2 非线程安全，DI 单例下并发必崩）。
2. Git I/O 在后台线程，集合变更在 UI 线程（两阶段 `RefreshAllAsync`）。
3. 远程 URL 经 `UrlHelper.EnsureSafeRemoteUrl` 校验（仅 HTTPS + 本地路径），错误消息经 `UrlHelper.RedactUrl` 脱敏。
4. 破坏性操作（Hard Reset / 删分支 / 清未跟踪 / 丢改动）必须 `ConfirmDanger` 二次确认。
5. VM 层禁止 `new Window`，不依赖 LibGit2Sharp（通过 `IGitService` 抽象）。
6. Push 的 `+force` 前缀严格由 `force` 参数决定——禁止无条件强推。
7. GitHub 鉴权端点必须 `HttpRequestMessage` + `ApplyAuth`，裸 `GetAsync` 会 401。

## Adding Features

- **新 Git 操作**：`IGitService.cs` → 对应 `LibGit2GitService.*.cs` partial → VM `[RelayCommand]` → View 绑定。
- **新 ViewModel**：继承 `ObservableObject`，注入 `IDialogService`/`IGitService`，在 `App.xaml.cs` `BuildServices()` 注册为 Singleton。
- **新 Converter**：在 `App.xaml` 注册，View 内 `{StaticResource}` 引用。

## MCP Tools (Roslyn LSP)

`.mcp.json` 注册了 `cwm-roslyn-navigator`。优先使用 `find_symbol` 查符号（省 token），`get_diagnostics` 快速校验（比 `dotnet build` 快）。Server 未安装时回退 Grep/Read。
