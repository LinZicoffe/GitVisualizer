# CLAUDE.md — GitVisualizer 开发指引

> 面向 AI 助手的项目上下文与开发约束。功能介绍与路线图见 [README.md](README.md)。
> 本文件与 README 互补：README 面向人（功能/路线图），本文件面向 AI（架构约束/约定/命令/坑点）。

## 项目概述

GitVisualizer 是基于 **WPF + LibGit2Sharp** 的 Windows 桌面 Git 图形客户端。纯 .NET 实现，**无需本地安装 Git CLI**（LibGit2Sharp 内置 libgit2 原生库）。提供仓库浏览、提交历史可视化（自绘分支图）、差异比对、分支/标签管理、GitHub 账号登录与远程仓库管理。

- 目标框架：`net8.0-windows`
- 主程序集 / 根命名空间：`GitVisualizer`
- 解决方案：`git可视化.sln`（根目录）

## 技术栈

| 技术 | 版本 | 用途 |
|---|---|---|
| .NET 8 | net8.0-windows | 运行时 |
| WPF | 内置 | UI 框架 |
| WPF-UI | 4.3.0 | Fluent / Mica 控件库（暗色主题） |
| LibGit2Sharp | 0.31.0 | Git 底层操作（纯 .NET） |
| CommunityToolkit.Mvvm | 8.3.2 | MVVM（Source Generator：`[ObservableProperty]` / `[RelayCommand]`） |
| Microsoft.Extensions.DependencyInjection | 8.0.1 | 依赖注入 |
| Microsoft.Xaml.Behaviors.Wpf | 1.1.135 | XAML 行为 |
| xUnit | 2.6.6 | 单元测试 |

## 架构约束（必须遵守）

### MVVM + 依赖注入
- 所有组件经 `Microsoft.Extensions.DependencyInjection` 注册，入口在 `App.xaml.cs` 的 `BuildServices()`。
- **全部注册为 Singleton**（含所有 ViewModel、Service、MainWindow）。设计前提：单仓库上下文。
- `IGitService` 为单例——**打开新仓库时内部自动 `Close()` 旧实例**，避免非托管资源泄漏。**禁止自行 new 多个 `Repository`。**

### ViewModel
- 所有 VM **直接继承 `ObservableObject`**（`partial class`）。
- 属性用 `[ObservableProperty] private <type> _name;`，命令用 `[RelayCommand] private async Task XxxAsync()`。
- 异步命令以 `Async` 结尾命名。

### 服务抽象（ViewModel 不直接依赖 LibGit2Sharp）
| 接口 | 职责 |
|---|---|
| `IGitService` | 本地 Git 操作（核心抽象，partial 实现，`IDisposable`） |
| `IDialogService` | 对话框：`Confirm`（普通二次确认）/ `ConfirmDanger`（破坏性确认）/ `Inform` / `Error` / `Prompt` / `PromptIdentity` / `PromptCredential` / `PromptGitHubToken` |
| `IGitHubService` | GitHub REST API（实现 `GitHubService : IDisposable`，释放 `HttpClient`） |
| `ICredentialStore` | PAT 凭据存储（`InMemoryCredentialStore` 线程安全；登录后写入，供 Push/Fetch 复用） |
| `Helpers/UrlHelper`（静态） | 远程 URL host 提取 / HTTPS-only 校验 / 错误脱敏。**VM 层解析 host 必须用它，不得依赖 `LibGit2GitService`（DIP）。** |

> **约定：VM 层禁止 `new Window`。** 窗口创建下沉到 `IDialogService`。破坏性操作经 `ConfirmDanger` 二次确认。

### IGitService partial 文件归属
`LibGit2GitService` 按职责拆为 partial 文件，**新增方法必须放进对应文件**：

| 文件 | 职责 |
|---|---|
| `LibGit2GitService.cs` | 构造 / `_repoLock` / 签名 / 路径解析 / Close(`CloseCore`) / `ValidateRemoteUrl` / `Clone` |
| `...Status.cs` | 状态 / 暂存 / 提交 |
| `...History.cs` | 分支 / 历史 / 引用 / Lane 图 |
| `...Diff.cs` | Diff / Patch 解析 |
| `...Network.cs` | Fetch / Pull / Push / 远程管理 |
| `...Misc.cs` | 标签 / 储藏 / 重置 / 配置 / 摘要 |

### 异步刷新（两阶段，性能关键）
`MainViewModel.RefreshAllAsync()`：
- **Phase 1（后台线程 `Task.Run`）**：所有 Git I/O + Lane 图构建 → 打包 `RefreshSnapshot`。
- **Phase 2（UI 线程）**：仅做集合赋值（`ApplySnapshot`）。

> **约定：Git I/O 与计算绝不在 UI 线程；集合变更只在 UI 线程。** 大仓库不卡顿依赖此模式。

### 线程安全（IGitService 单例，必须遵守）
- libgit2 的 `Repository` **非线程安全**。`LibGit2GitService` 是 DI 单例，后台刷新（`Task.Run`）与 UI 线程、Fetch/Pull/Push 会并发访问同一 `_repo`——不加锁会导致崩溃 / 索引损坏 / 脏读。
- **所有 `_repo` 访问必须包在 `lock (_repoLock)` 内**（`private readonly object _repoLock`）。新增访问 `_repo` 的 public 方法，第一行就 `lock (_repoLock)`。
- 选 `Monitor`（`lock`）而非 `SemaphoreSlim`：Monitor **可重入**，内部调用链（`Open→CloseCore/Summarize`、`DiffCommitVsParent→DiffCommits`、`Init→Open`）同线程再次进入不会自死锁。
- `CloseCore()` 是「调用方已持锁」版本的无锁 Close；`Close()` = `lock { CloseCore(); }`。

### 自绘提交图
- `CommitGraphControl` 继承 `FrameworkElement`，`OnRender` + `DrawingContext` 直接绘制。
- Lane 分配由 `CommitGraphBuilder`（拓扑 + Time 排序，单遍构建）完成；节点间贝塞尔曲线连接。
- **Pen / 画笔已冻结缓存**——**禁止在 `OnRender` 内反复 `new Pen`**。
- **几何缓存**：跨 lane 贝塞尔形状仅由 `(fromLane, toLane, rowDelta)` 决定，按此键缓存为冻结的归一化 `StreamGeometry`，渲染时 `TranslateTransform` 平移到实际行。**禁止在 `OnRender` 内为每条边 `new StreamGeometry`。** 节点集变化时 `_bezierCache` 随 `RebuildLookup` 清空。
- `CommitGraphBuilder` 保留 `List.IndexOf`（多 lane 指向同一 sha 时首匹配语义稳定；lane 数小，O(n) 可忽略），仅做单遍构建优化——**勿改用 Dictionary 覆盖 lane 目标（会破坏首匹配语义）。**
- 只渲染可见视口（虚拟化）。

## 目录结构

```
git可视化/
├── App.xaml(.cs)        # 入口 + DI 容器 + 全局 Converter（Bool2Vis 等）
├── MainWindow.xaml(.cs) # FluentWindow 三栏布局
├── Models/              # 不可变 record 风格数据模型
├── Services/            # IGitService/IDialogService/IGitHubService + 实现（partial）
├── ViewModels/          # MainViewModel + 子 VM（Sidebar/History/Changes/CommitDetail/GitHubLogin）
├── Views/               # XAML 视图（Sidebar/History/Changes/CommitDetail）
├── Controls/            # CommitGraphControl（自绘）
├── Helpers/             # CommitGraphBuilder + Converters + Humanizer + UrlHelper
└── git可视化.csproj

GitVisualizer.Tests/     # xUnit（⚠️ 未加入 .sln，需显式指定运行）
```

## 构建与测试命令

```bash
# 构建解决方案
dotnet build git可视化.sln
dotnet build git可视化.sln -c Release

# 运行
dotnet run --project git可视化/git可视化.csproj

# 运行测试（⚠️ 测试项目未在 .sln 内，必须显式指定）
dotnet test GitVisualizer.Tests/GitVisualizer.Tests.csproj
```

> **坑 1：** `dotnet test git可视化.sln` **不会**运行测试（测试项目未加入解决方案）。
> **坑 2：** `--no-incremental` 是 `build` 专用标志，**不能**用于 `test`。强制全新构建测试：
> `dotnet build GitVisualizer.Tests/GitVisualizer.Tests.csproj --no-incremental && dotnet test GitVisualizer.Tests/GitVisualizer.Tests.csproj`

## 编码约定

- **命名空间统一 `GitVisualizer.*`**（已从中文 `git可视化` 迁移完成）。新文件 namespace 与目录对齐（如 `Services/` → `GitVisualizer.Services`）。
- **注释与文档用中文**，与现有代码库一致。
- Model 用不可变风格（只读属性 / record 语义）。
- XAML 值转换器统一在 `App.xaml` 注册，View 内用 `{StaticResource Key}` 引用，**禁止重复声明**。常用键：`Bool2Vis`。
- 对话框优先用 **XAML + partial 代码后置**（`RemoteManagementWindow`、`GitHubBrowserWindow` 已迁移）；**弃用 `FrameworkElementFactory` 代码构建模板**。
- **远程 URL 一律经 `UrlHelper.EnsureSafeRemoteUrl` 校验**；面向用户的错误消息经 `UrlHelper.RedactUrl` 脱敏。**禁止**在 URL 或错误消息中暴露 token。
- **无 `await` 的方法不要写 `async`**：纯同步逻辑（读配置、弹模态框）应返回 `Task.CompletedTask` 的同步形式，避免 `async/await Task.CompletedTask` 死代码。

## 添加功能流程

### 新增 Git 操作
1. `IGitService.cs` 加方法签名
2. `LibGit2GitService.*.cs` 对应 partial 实现（按归属表）
3. 相关 VM 加 `[RelayCommand]` 异步命令，结束调 `_parent?.RefreshAllAsync()` 刷新
4. View XAML 绑定命令

### 新增 ViewModel
1. 继承 `ObservableObject`（`partial class`），构造注入 `IDialogService` / `IGitService`
2. `App.xaml.cs` 的 `BuildServices()` 注册为 Singleton：`services.AddSingleton<MyViewModel>();`

## 关键约束与已知坑点

- **`_repo` 线程安全**：所有访问 `_repo` 必须 `lock (_repoLock)`（见「线程安全」小节）。libgit2 非线程安全，并发访问必崩。
- **GitHub 鉴权**：调用需鉴权端点（`/user/repos`、`/repos/{name}`）**必须**用 `HttpRequestMessage` + `ApplyAuth(req, _token!)` 携带 `Authorization: token` 头。裸 `HttpClient.GetAsync` 会返回 401（已修复的 bug，勿复发）。
- **远程 URL 安全**：`Clone` / `AddRemote` / `SetRemoteUrl` 必须先 `ValidateRemoteUrl`（→ `UrlHelper.EnsureSafeRemoteUrl`）。仅 HTTPS + 本地路径放行；面向用户的错误消息用 `UrlHelper.RedactUrl` 脱敏。**禁止**在 URL 内嵌 token。
- **`RenameRemote` 保留配置**：改名时必须保留 `PushUrl` 与自定义 fetch/push refspec，**禁止** delete-rebuild（会丢数据）。
- **提交身份校验**：提交前自动校验 `user.name` / `user.email`，缺失时弹窗引导配置；`GetSignature` 不再静默写默认身份。
- **破坏性操作二次确认**：Hard Reset / 删除分支 / 清理未跟踪 / 丢弃改动，**必须**经 `IDialogService.ConfirmDanger` 确认。
- **异常不静默**：`DiscardWorkspaceChanges`（按状态分流：未跟踪→删文件，已跟踪→Checkout）等收集所有失败路径，**禁止吞异常**；空 `catch` 需收窄到具体异常类型（如 `GitServiceException`）。
- **CommitDetail 异步竞态**：`ShowAsync` 用 `_showToken` 防护，快速切换提交时丢弃过期 Diff 结果。`SelectCommit` 是同步回调，fire-and-forget 触发 `ShowAsync`。
- **GitHubService 资源**：实现 `IDisposable`，异常仅捕获网络层（`HttpRequestException` / `TaskCanceledException`），`ExtractMessage` 失败返回固定文案而非回显 body。
- **Push force 语义（P0，勿复发）**：`Push` 的 refspec objectSpecifier 前导 `+`（允许非快进覆盖远程）**必须由 `force` 参数决定**（`force ? "+" : ""`）。历史 bug 是无条件 `+`，导致**所有普通 push 静默强推**、覆盖远程他人提交。回归测试 `GitVisualizer.Tests/PushForceBehaviorTests.cs` 守护。
- **`async void` IMessenger 接收器必须包 try/catch**：`WeakReferenceMessenger` **不捕获**接收器异常，`async void Receive(...)` 的未处理异常会冒泡到 `DispatcherUnhandledException` 致崩溃。`MainViewModel.Receive(OpenRemoteManagerRequestedMessage)` 是正确范式（try/catch + `OperationCanceledException` 静默）。
- **`Dispose` 非阻塞**：`LibGit2GitService.Dispose` 用 `Monitor.TryEnter(_repoLock, 5s)` 而非阻塞 `Close()`——后台网络操作持锁时无限等待会冻结应用退出。超时未获锁则跳过显式释放，交进程退出回收 native 句柄。
- **子 VM 长操作复用应用级 CT**：`IRefreshCoordinator` 暴露 `CancellationToken`（`App.OnExit` 时 Cancel）。侧栏 fetch/push 等命令**必须**复用它并在 `OperationCanceledException` 静默，与 Clone/Fetch/Pull/Push 取消语义一致。
- **去重 `RetrieveStatus` 扫描**：`RefreshAllAsync` 先 `GetStatus()` 再把 `status.Count` 传给 `Summarize(int? pendingChanges)`，避免两次全工作区扫描。独立调用 `Summarize()`（Open/Clone/Init）不传值则自行扫描。
- **窗口层错误消息脱敏**：`RemoteManagementWindow` / `GitHubBrowserWindow` 的状态栏错误消息**必须**经 `UrlHelper.RedactUrl`，与 VM 层一致。
- **远程 URL 显示脱敏**：远程 URL 的**只读显示**（远程管理列表 / 侧栏列表的 `TextBlock`）**必须**绑定 `RemoteInfo.RedactedUrl`（剥离 userinfo），**禁止**直接绑 `Url`——历史遗留的含 token URL 会明文泄漏。但**编辑入口**（`SetRemoteUrl` 的 Prompt 默认值）用真实 `Url`：编辑需要真实值，脱敏值写回会破坏 URL。
- **Revert 用普通 Confirm**：`git revert` 非破坏性（创建反向提交、不重写历史），与 Soft/Mixed reset 同级——加**普通 `IDialogService.Confirm`** 二次确认，**不用 `ConfirmDanger`**（`ConfirmDanger` 仅限 Hard / 删分支 / 清未跟踪 / 丢弃改动 4 类不可逆操作）。新增同类「非破坏但扰动工作区」的操作同理分级。
- **测试项目未在 .sln**（见命令坑 1）。

## MCP 工具使用（Roslyn LSP）

本项目配置了 `cwm-roslyn-navigator` MCP server（见 `.mcp.json`）。启用后优先使用 LSP 工具，省 token：

- **DO** 用 Roslyn MCP（`find_symbol` / `find_references` / `get_diagnostics`）而非读整文件——查单个符号/类型用符号查找，避免读 500 行文件。
- **DO** 修改后用 `get_diagnostics` 代替 `dotnet build` 做快速校验（更快、返回结构化诊断）。
- **DON'T** 为找单个方法/类型读整个文件；先用 `find_symbol`。
- 若 server 未安装，上述工具不可用，回退到 Grep/Read 即可。

## Git 工作流约定（重要）

- **未经用户明确要求，禁止执行 `git commit` / `push` / 分支操作。**
- commit message 风格：`<type>: <中文描述>`，type ∈ `{feat, fix, refactor, docs, chore}`；多类变更用 body 分区说明。
