# Git 可视化（GitVisualizer）

一个基于 WPF + LibGit2Sharp 的 Windows 桌面 Git 图形化客户端，提供仓库浏览、提交历史可视化、差异比对、分支/标签管理等核心功能。无需本地安装 Git CLI，纯 .NET 实现。

---

## ✨ 功能特性

### 迭代 1（已完成）

| 模块 | 功能 |
|------|------|
| **仓库管理** | 打开本地仓库、克隆远程仓库、初始化新仓库 |
| **状态与暂存** | 三栏式变更视图（未跟踪 / 已修改 / 已暂存），单文件或批量暂存/取消暂存，丢弃工作区改动，清理未跟踪文件 |
| **提交** | 提交信息输入、Amend 上一提交、允许空提交、提交前身份校验 |
| **分支** | 列出本地/远程分支、创建/删除/切换分支、显示上游跟踪与 ahead/behind |
| **标签** | 列出标签、创建轻量/附注标签、删除标签 |
| **历史浏览** | 拓扑排序的提交时间线、自绘 Lane 分支图（贝塞尔曲线合并可视化）、按 SHA/作者/标题过滤、Ref decorate 显示 |
| **差异比较** | 提交 vs 父提交 Diff、行级着色渲染（增/删/上下文/Hunk 头）、文件头正确识别 |
| **撤销/重置** | Revert 提交、Soft/Mixed/Hard 重置（破坏性操作二次确认） |
| **储藏** | 列出储藏条目 |
| **UI** | WPF-UI 4 暗色主题、Mica 背景特效、PerMonitorV2 高 DPI |

---

## 🛠 技术栈

| 技术 | 版本 | 用途 |
|------|------|------|
| [.NET 8](https://dotnet.microsoft.com/) | net8.0-windows | 运行时 |
| [WPF](https://github.com/dotnet/wpf) | 内置 | UI 框架 |
| [WPF-UI](https://github.com/lepoco/wpfui) | 4.3.0 | Fluent / Mica 控件库 |
| [LibGit2Sharp](https://github.com/libgit2/libgit2sharp) | 0.31.0 | Git 操作底层（纯 .NET，无需安装 Git） |
| [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/Mvvm) | 8.3.2 | MVVM 框架（Source Generator 命令/属性） |
| [Microsoft.Extensions.DependencyInjection](https://nuget.org/packages/Microsoft.Extensions.DependencyInjection) | 8.0.1 | 依赖注入 |

---

## 📁 项目结构

```
git可视化/
├── App.xaml / App.xaml.cs          # 应用入口、DI 容器、全局资源（Converter）
├── MainWindow.xaml / .cs           # 主窗口（FluentWindow + 三栏布局）
├── AssemblyInfo.cs
├── app.manifest
│
├── Models/                         # 数据模型（不可变 record 风格）
│   ├── RepositoryInfo.cs           #   仓库摘要信息
│   ├── CommitModel.cs              #   提交显示模型
│   ├── CommitGraphNode.cs          #   图节点 + Lane 边
│   ├── BranchModel.cs              #   分支模型
│   ├── TagModel.cs                 #   标签模型
│   ├── StashModel.cs               #   储藏模型
│   ├── FileChangeModel.cs          #   工作区变更条目
│   ├── DiffEntryModel.cs           #   Diff 条目（含 ChangeKind 枚举）
│   └── DiffLineModel.cs            #   Diff 单行（含 DiffLineType 枚举）
│
├── Services/                       # 服务层
│   ├── IGitService.cs              #   Git 操作抽象接口（IDisposable）
│   ├── IDialogService.cs           #   对话框抽象接口
│   ├── IGitHubService.cs           #   GitHub REST API 抽象
│   ├── ICredentialStore.cs         #   PAT 凭据存储抽象（线程安全，IDisposable）
│   ├── IRefreshCoordinator.cs      #   刷新协调抽象（子 VM 经它请求刷新，解耦父 VM）
│   ├── IRemoteOperationsService.cs #   远程操作抽象（Fetch/Pull/Push/远程管理/GitHub浏览）
│   ├── LibGit2GitService.cs        #   主实现（构造/_repoLock/签名/路径解析/Close/Clone/ValidateRemoteUrl）
│   ├── LibGit2GitService.Status.cs #   partial: 状态/暂存/提交
│   ├── LibGit2GitService.History.cs#   partial: 分支/历史/引用/Lane 图
│   ├── LibGit2GitService.Diff.cs   #   partial: Diff/Patch 解析
│   ├── LibGit2GitService.Network.cs#   partial: Fetch/Pull/Push/远程管理
│   ├── LibGit2GitService.Misc.cs   #   partial: 标签/储藏/重置/配置/摘要
│   ├── GitHubService.cs            #   GitHub API 实现（IDisposable）
│   ├── RemoteOperationsService.cs  #   远程操作实现（从 MainVM 抽出，含凭据预取）
│   ├── GitServiceException.cs      #   异常层次
│   ├── DialogService.cs            #   对话框实现（WinForms + WPF）
│   ├── InputDialogWindow.cs        #   文本输入对话框
│   ├── IdentityDialogWindow.cs     #   提交身份对话框
│   ├── CredentialDialogWindow.cs   #   HTTPS 凭据输入对话框（PAT）
│   ├── GitHubLoginDialog.cs        #   GitHub 登录对话框
│   ├── GitHubBrowserWindow.xaml    #   GitHub 仓库浏览/创建/克隆
│   └── RemoteManagementWindow.xaml #   远程管理（增删改 URL、Fetch/Push）
│
├── Messages/                       # VM 间解耦消息（CommunityToolkit IMessenger）
│   ├── CommitSelectedMessage.cs    #   History 选中提交 → CommitDetail
│   └── OpenRemoteManagerRequestedMessage.cs  # Sidebar → MainVM 打开远程管理
│
├── ViewModels/                     # MVVM ViewModel 层（均直接继承 ObservableObject）
│   ├── MainViewModel.cs            #   主 VM：仓库生命周期 + 刷新协调（IRefreshCoordinator/IRemoteManagerHost）
│   ├── RepositorySidebarViewModel.cs#   侧边栏：分支/远程/标签/储藏
│   ├── HistoryViewModel.cs         #   历史列表 + 过滤 + 重置/Revert
│   ├── ChangesViewModel.cs         #   三栏变更 + 提交
│   ├── CommitDetailViewModel.cs    #   提交详情 + 文件 Diff（ShowAsync 竞态防护）
│   └── GitHubLoginViewModel.cs     #   GitHub 登录 / 登出
│
├── Views/                          # XAML 视图
│   ├── SidebarView.xaml            #   左侧栏
│   ├── HistoryView.xaml            #   中央上方历史区
│   ├── ChangesView.xaml            #   中央下方变更/提交区
│   └── CommitDetailView.xaml       #   右侧详情区
│
├── Controls/                       # 自定义控件
│   └── CommitGraphControl.cs       #   自绘提交图（FrameworkElement + OnRender）
│
└── Helpers/                        # 辅助工具
    ├── CommitGraphBuilder.cs       #   Lane 分配算法（拓扑排序，单遍构建）
    ├── Converters.cs               #   XAML 值转换器 + Lane 配色
    ├── Humanizer.cs                #   相对时间 / 短 SHA
    └── UrlHelper.cs                #   远程 URL host 提取 / HTTPS 校验 / UNC·file:// 拒绝 / 脱敏（Uri.TryCreate）
```

---

## 🚀 快速开始

### 环境要求

- **Windows 10 1809+** 或 **Windows 11**
- **.NET 8 SDK**（[下载](https://dotnet.microsoft.com/download/dotnet/8.0)）
- Visual Studio 2022 17.8+ 或 VS Code（可选）

### 构建与运行

```bash
# 克隆或下载项目后，在解决方案根目录执行：
dotnet build git可视化.sln -c Release

# 运行（Debug 模式）
dotnet run --project git可视化/git可视化.csproj
```

或在 Visual Studio 中打开 `git可视化.sln`，按 **F5** 调试运行。

> **无需安装 Git CLI** — LibGit2Sharp 内置了完整的 libgit2 原生库。

---

## 🏗 架构设计

### MVVM + 依赖注入

所有组件通过 `Microsoft.Extensions.DependencyInjection` 管理：

```
App.xaml.cs (BuildServices)
  ├── IDialogService          → DialogService            (单例)
  ├── ICredentialStore        → InMemoryCredentialStore  (单例, IDisposable)
  ├── IGitService             → LibGit2GitService        (单例, IDisposable)
  ├── IGitHubService          → GitHubService            (单例, IDisposable)
  ├── IRemoteOperationsService → RemoteOperationsService (单例, 从 MainVM 抽出)
  ├── IMessenger              → WeakReferenceMessenger   (单例, VM 间解耦通信)
  ├── MainViewModel                                       (单例, 注入上述服务 + 所有子 VM)
  │     实现 IRefreshCoordinator / IRemoteManagerHost / IRecipient<...>
  ├── RepositorySidebarViewModel                          (单例, 注入 IDialogService + IGitService + IMessenger)
  │     SetCoordinator 回填 IRefreshCoordinator + IRemoteOperationsService
  ├── HistoryViewModel                                    (单例, 注入 IDialogService + IGitService + IMessenger)
  │     SetCoordinator 回填 IRefreshCoordinator
  ├── ChangesViewModel                                    (同上)
  ├── CommitDetailViewModel                               (单例, 注入 IDialogService + IGitService)
  └── MainWindow                                          (单例)
```

`IGitService` 为单例——打开新仓库时内部自动 `Close()` 旧实例，避免非托管资源泄漏。

> **VM 间解耦（迭代 2 加固）**：子 ViewModel 不再反向持有具体 `MainViewModel` 类型。刷新经 `IRefreshCoordinator` 接口（保留 `await` 语义），提交选中经 `CommitSelectedMessage` 广播（CommitDetail 由 MainVM 订阅转发），远程管理请求经 `OpenRemoteManagerRequestedMessage`。DI 单例下的构造器循环依赖通过构造后 `SetCoordinator(...)` 回填接口解决（类型安全，非具体类）。


### 异步刷新模式

`MainViewModel.RefreshAllAsync()` 采用两阶段模式：

```
┌─ Phase 1: Task.Run (后台线程) ────────────────────────┐
│  捕获 _repoGeneration + CancellationToken              │
│  git.Summarize()          ← 仓库摘要                   │
│  git.GetBranches()        ← 分支列表                   │
│  git.GetHistory()         ← 提交历史 + Lane 图构建      │
│  git.GetStatus()          ← 工作区状态                 │
│  git.GetTags/Stashes/...  ← 其他只读数据               │
│  → 打包成 RefreshSnapshot                              │
└────────────────────────────────────────────────────────┘
                         ↓ await
┌─ Phase 2: UI 线程 ────────────────────────────────────┐
│  if (gen != _repoGeneration) return;  ← 仓库已切换则丢弃 │
│  Repository = snapshot.Info                            │
│  Sidebar.ApplySnapshot(snapshot)                       │
│  History.ApplySnapshot(snapshot)                       │
│  Changes.ApplySnapshot(snapshot)                       │
│  CommitDetail.Clear()                                  │
└────────────────────────────────────────────────────────┘
```

这样所有 Git I/O 和计算在后台线程执行，UI 线程仅做集合赋值，大仓库也不会卡顿。

> **仓库切换代际令牌（`_repoGeneration`）**：Open / Clone / Init 时自增；后台任务回 UI 前若代际已变则丢弃快照，避免用户在刷新/克隆等待期间切换仓库后被旧结果覆盖（P1 快照错配）。所有长跑操作（Clone / Fetch / Pull / Push / GitHub HTTP）经 `CancellationToken` 响应取消，`App.OnExit` 先 Cancel 再 Dispose。


### 线程安全（IGitService 单例）

libgit2 的 `Repository` **非线程安全**，而 `IGitService` 是 DI 单例——后台刷新（`Task.Run`）、UI 线程、Fetch/Pull/Push 会并发访问同一 `_repo`。`LibGit2GitService` 用 `private readonly object _repoLock`（可重入 `Monitor`）串行化所有 `_repo` 访问，包括 `IsRepositoryOpen` / `RepositoryPath` 属性（避免 `CloseCore()` 并发 Dispose 时读到半释放对象），杜绝崩溃 / 索引损坏 / 脏读。选 `lock` 而非 `SemaphoreSlim` 是因为内部调用链（`Open→Summarize`、`DiffCommitVsParent→DiffCommits`）需同线程重入。

长跑操作（Clone / Fetch / Pull / Push）支持协作式取消——`IGitService` 4 个方法接收 `CancellationToken`：Clone 在 libgit2 回调内检查取消（新建仓库可安全清理半成品），Fetch / Pull / Push 仅入口检查（保守策略，不在 native 调用中途打断以免损 `.git`）。GitHub HTTP 调用经 `HttpClient.SendAsync(req, ct)` 真正可取消。

### Git 操作抽象

`IGitService` 接口完整定义了所有 Git 操作，ViewModel 不直接依赖 LibGit2Sharp，便于未来替换为 CLI 实现或 Mock 测试。

### 提交图渲染

`CommitGraphControl` 继承 `FrameworkElement`，通过 `OnRender` 直接使用 `DrawingContext` 绘制：
- Lane 分配由 `CommitGraphBuilder` 完成（拓扑 + Time 排序，单遍构建）
- 节点间用贝塞尔曲线连接（分支合并/分叉）
- 跨 lane 贝塞尔按 `(fromLane, toLane, rowDelta)` 缓存为冻结的归一化几何，`TranslateTransform` 定位——滚动时不重复构建；Pen / 画笔均已冻结缓存
- 只渲染可见视口范围内的行（虚拟化）

---

## 🧩 开发指南

### 添加新的 Git 操作

1. 在 `IGitService.cs` 接口中添加方法签名
2. 在 `LibGit2GitService.*.cs` 对应的 partial 文件中实现
3. 在相关 ViewModel 中添加 `[RelayCommand]` 命令
4. 在 View 的 XAML 中绑定命令

### 添加新的 ViewModel

```csharp
public partial class MyViewModel : ObservableObject
{
    private readonly IDialogService _dialogs;
    private readonly IGitService _git;

    public MyViewModel(IDialogService dialogs, IGitService git)
    {
        _dialogs = dialogs;
        _git = git;
    }

    [ObservableProperty] private string _myProperty = string.Empty;

    [RelayCommand]
    private async Task DoSomethingAsync()
    {
        // 使用 _git 执行操作
        // 通过 _parent?.RefreshAllAsync() 刷新 UI
    }
}
```

然后在 `App.xaml.cs` 的 `BuildServices()` 中注册：
```csharp
services.AddSingleton<MyViewModel>();
```

### Converter 资源

所有 XAML 值转换器统一声明在 `App.xaml` 中，任何 View 都可直接通过 `{StaticResource Key}` 引用，无需重复声明。

---

## 🔒 安全与防护

- 所有破坏性操作（Hard Reset、删除分支、清理未跟踪文件、丢弃改动）**必须**经过二次确认对话框
- 提交前自动校验 `user.name` / `user.email`，缺失时弹窗引导配置
- **远程 URL 安全校验**：克隆 / 添加 / 改远程 URL 一律经 `UrlHelper.EnsureSafeRemoteUrl`——基于 `Uri.TryCreate` 规范化，**仅放行 HTTPS 与本地盘符/POSIX 路径**，拒绝：
  - 明文 `http://`（凭据明文传输）
  - 内嵌 `user:pass@` / `token@` 的 userinfo（`Uri.UserInfo` 检测）
  - **UNC 网络路径 `\\server\share`**（SMB 出站会泄漏 NTLM 哈希）
  - **`file://` 协议**（克隆流程不应访问本地 file URI，请用「打开仓库」）
  - 大小写混合 scheme 绕过、IDN 同形 host（由 `Uri` 规范化覆盖）
- **错误脱敏**：所有远程操作（Clone / Fetch / Pull / Push / AddRemote）的异常消息经 `UrlHelper.RedactUrl` 剥离内嵌凭据后再展示，避免 `.git/config` 残留的含 token URL 经 LibGit2Sharp 错误消息弹窗泄漏；`RemoteManagementWindow` / `GitHubBrowserWindow` 的状态栏错误消息同样脱敏
- **远程 URL 显示脱敏**：远程管理列表与侧栏列表的只读显示绑定 `RemoteInfo.RedactedUrl`（剥离内嵌 userinfo），避免历史遗留的含 token URL 明文出现在界面；编辑入口（改 URL 的 Prompt 默认值）仍用真实 `Url`——编辑需要真实值，脱敏值写回会破坏 URL
- **Push 非快进保护**：普通 push（`force:false`）对非快进远程会**失败而非覆盖**，只有显式 force push 才改写远程历史——refspec 前导 `+`（允许非快进）严格由 `force` 开关决定，回归测试 `PushForceBehaviorTests` 守护
- **克隆目标路径校验**：`LibGit2GitService.Clone` 经 `EnsureSafeDestPath` 拒绝含 `..` 上跳的路径，防路径遍历（GitHub API 返回的 repo name 若含 `../` 会被拦截）
- **资源释放**：`GitHubService` / `LibGit2GitService` / `InMemoryCredentialStore` / `MainViewModel` 均实现 `IDisposable`；`LibGit2GitService` 用 `_disposed` 卫语句 + finalizer 兜底；`GitHubService.Dispose` 清空 `_token` 缩短 PAT 留存；`InMemoryCredentialStore.Dispose` 清空字典解除引用
- **关闭协调**：`MainViewModel` 持应用级 `CancellationTokenSource`，`App.OnExit` 先 `MainViewModel.Dispose()`（Cancel 所有长跑操作）再 `_services.Dispose()`，杜绝后台任务访问已释放的 `_repo` 导致 `ObjectDisposedException`
- `DiscardWorkspaceChanges` 按文件状态分流（未跟踪→删除，已跟踪→还原），收集所有失败路径，不静默吞异常
- **可访问性**：侧栏图标按钮（新建分支/远程管理/Fetch/Push 等）补 `AutomationProperties.Name`，屏幕阅读器可朗读

---

## 🗺 路线图

基于 [`Git操作清单文档.md`](Git操作清单文档.md) 的完整功能规划：

### 迭代 2 — 远程协作
- [ ] Fetch / Pull / Push（含进度条与凭据管理）
- [ ] 远程仓库管理（增/删/改 URL）
- [ ] Merge / Cherry-pick
- [ ] 设置面板（Git 配置编辑器）
- [ ] 亮色/暗色主题切换

### 迭代 3 — 高级功能
- [ ] Stash apply / pop / drop / branch
- [ ] Rebase（交互式）
- [ ] 冲突解决可视化
- [ ] Blame 行级追溯
- [ ] Reflog 恢复
- [ ] 子模块支持

### 迭代 4 — 可扩展性
- [ ] 单元测试项目
- [ ] 国际化（中/英文 .resx）
- [ ] 插件系统
- [ ] Bisect 向导

---

## 📄 许可证

本项目为学习/个人使用，暂未指定开源许可证。

---

## 📝 文档

- [Git 操作清单文档](Git操作清单文档.md) — 完整的 Git 操作分类与 LibGit2Sharp API 映射，作为功能设计参考

---

## 📋 变更记录

### 2026-07-01

#### 🛠 加固：三轮代码审查整改（线程安全 / 资源管理 / 危险分级 / 代码规范）

对四代理并行深度审查（覆盖 30+ 源文件，发现 ~40 项）进行分轮修复，重点解决线程阻塞、凭据预取死锁与危险操作分级不一致。

- **凭据预取 UI 冻结（P0）**：`RemoteOperationsService.EnsureCredentialAsync` 原先在 UI 线程同步调用 `_git.GetRemotes()`，后台网络操作持锁时导致 UI 冻结。改为 `await Task.Run(() => _git.GetRemotes())` 异步执行；`EnsureCredentialForCurrentUpstreamAsync` 同理改为 `await Task.Run(() => _git.GetBranches())`。
- **公共方法移至正确 partial 文件（P2）**：`GetRemotes()` 从 `LibGit2GitService.Diff.cs` 移至 `LibGit2GitService.Network.cs`，与 partial 职责划分一致。
- **命令命名修正（P2）**：`ManageRemotesAsync`（void）→ `ManageRemotes`，遵循「仅 `async Task` 方法用 `Async` 后缀」的约定。
- **危险操作分级修正（P2）**：三处删除远程操作从 `ConfirmDanger` 降为普通 `Confirm`——删除远程仅移除本地配置、可随时 `git remote add` 还原，不属于不可逆数据丢失。`ConfirmDanger` 严格限定为 Hard / 删分支 / 清未跟踪 / 丢弃改动四类。
- **远程名称安全校验（P2）**：新增 `ValidateRemoteName()` 正则校验（仅允许 `[a-zA-Z0-9][a-zA-Z0-9._\\-]*`），防止特殊字符污染 `.git/config`。窗口层与服务层双重防护。
- **ResetMode.Keep 文档化（P2）**：`Reset` 方法添加注释说明 LibGit2Sharp 0.31 未提供 `Keep` 模式，回退为 `Mixed`。
- **DialogService 空引用防护（P2）**：`ActiveWindow` 属性尾部分支 `MainWindow` 之后加 `?? throw new InvalidOperationException(...)`，防止启动竞态下 `Win32Window(null)` 崩溃。
- **About 对话框文本更新**：版本描述从「迭代 1」更新为「迭代 2：仓库管理 · 状态暂存 · 提交 · 分支 · 历史图 · Diff · 远程协作 · GitHub 集成」。
- **影响文件**：`Services/LibGit2GitService.Network.cs`、`Services/LibGit2GitService.Diff.cs`、`Services/LibGit2GitService.Misc.cs`、`Services/RemoteOperationsService.cs`、`Services/RemoteManagementWindow.xaml.cs`、`Services/DialogService.cs`、`ViewModels/RepositorySidebarViewModel.cs`、`MainWindow.xaml.cs`。
- **验证**：`dotnet build git可视化.sln` 0 警告 0 错误。

**设计权衡说明**：Fetch/Pull/Push 在网络传输期间持有 `_repoLock` 是本项目已知的设计权衡——libgit2 `Repository` 非线程安全，将网络移出锁会导致并发访问风险。当前用后台 `Task.Run` + `Dispose` 超时释放作为缓解，重构为细粒度锁计划纳入迭代 3。

### 2026-06-18

#### 🛠 加固：代码审查第 2 批整改（数据安全 / 关闭时序 / 异步正确性 / 性能）

对三方交叉代码审查（自审 + 另一 AI 复核）确认的 P0/P1 问题集中修复，重点防御远程数据丢失与退出崩溃。

- **Push 强推失效（P0）**：`LibGit2GitService.Push` 的 refspec 前导 `+`（允许非快进覆盖）此前**无条件**写入，导致所有普通 push 都静默强推、可能覆盖远程他人提交——这是最严重的数据安全缺陷。改为严格按 `force` 开关决定（`force ? "+" : ""`），并新增回归测试 `PushForceBehaviorTests`（用本地 bare remote 构造非快进分叉，断言 `force:false` 抛 `GitServiceException` 且**远程引用未被覆盖**，`force:true` 才覆盖）。
- **关闭时序（P0）**：侧栏 Fetch/Push 此前传 `cancellationToken: default` 且无 `IsRepositoryOpen` 前置检查，应用关闭/切仓库时无法及时取消，存在访问已释放 `_repo` 的崩溃风险。`IRefreshCoordinator` 新增 `CancellationToken` 属性，子 VM 复用应用级令牌并静默 `OperationCanceledException`。
- **`Dispose` 非阻塞（P0）**：`LibGit2GitService.Dispose` 改用 `Monitor.TryEnter(_repoLock, 5s)`——后台网络操作持锁时不再无限阻塞应用退出；超时则交进程退出回收 native 句柄。
- **`async void` 异步兜底（P1）**：`MainViewModel.Receive(OpenRemoteManagerRequestedMessage)` 的 `async void` 未处理异常会冒泡 `DispatcherUnhandledException` 致崩溃（修正原先「Messenger 会捕获」的错误注释），补 try/catch。
- **去重状态扫描（P1）**：`Summarize(int? pendingChanges)` 接受预计算计数，`RefreshAllAsync` 先 `GetStatus` 再复用 `status.Count`，消除大仓库刷新时 `RetrieveStatus` 的第二次全工作区扫描。
- **窗口层脱敏（P1）**：`RemoteManagementWindow` / `GitHubBrowserWindow` 的所有状态栏错误消息统一经 `UrlHelper.RedactUrl`，与 VM 层一致，防 token/凭据 URL 经 LibGit2Sharp 错误消息泄漏。
- **Revert 确认分级**：原计划给 `Revert` 加 `ConfirmDanger`，复核后改为**普通 `Confirm`**——`git revert` 非破坏性（创建反向提交、不重写历史），与 Soft/Mixed reset 同级，按危险分层不应升至 `ConfirmDanger`（仅 Hard / 删分支 / 清未跟踪 / 丢弃改动 4 类不可逆操作），但仍加普通二次确认以防误点触发冲突。
- **远程 URL 显示入口脱敏（复核补强）**：审查指出上一批只堵了「错误消息泄漏」、漏了「显示入口泄漏」——远程管理列表 / 侧栏列表原本直接绑 `RemoteInfo.Url`，历史遗留的含 token URL 会明文显示。补 `RemoteInfo.RedactedUrl` 只读属性，2 处只读 `TextBlock` 改绑它；编辑入口 Prompt 默认值保持真实 `Url`。
- **影响文件**：`Services/LibGit2GitService.Network.cs`、`Services/LibGit2GitService.cs`、`Services/LibGit2GitService.Misc.cs`、`Services/IGitService.cs`、`Services/IRefreshCoordinator.cs`、`Services/RemoteManagementWindow.xaml(.cs)`、`Services/GitHubBrowserWindow.xaml.cs`、`Views/SidebarView.xaml`、`ViewModels/MainViewModel.cs`、`ViewModels/RepositorySidebarViewModel.cs`、`ViewModels/HistoryViewModel.cs`、`GitVisualizer.Tests/PushForceBehaviorTests.cs`(新)。
- **验证**：`dotnet build` 0 警告 0 错误；`dotnet test GitVisualizer.Tests/GitVisualizer.Tests.csproj` 44/44 通过（42 既有 + 2 新增）。

### 2026-06-16

#### 🛠 加固：代码审查整改（并发安全 / URL 安全 / 性能 / 异步正确性）

对一次系统性代码审查发现的 P0–P2 问题集中修复，覆盖线程安全、凭据安全、渲染性能与异步竞态。

- **并发安全（P0）**：`LibGit2GitService` 引入 `_repoLock`（可重入 `Monitor`），串行化所有 libgit2 `Repository` 访问。此前后台刷新与 UI / 网络操作并发访问非线程安全的 `_repo`，可能导致崩溃、索引损坏或脏读。
- **远程 URL 安全（P0）**：新增 `Helpers/UrlHelper.cs`——克隆 / 添加 / 改远程时强制 HTTPS-only 校验，拒绝明文 HTTP 与内嵌 `user:pass@` 的 URL；克隆失败清理半成品目录，错误消息经脱敏后展示。`RenameRemote` 改为保留 PushUrl 与自定义 refspec（原删后重建会丢配置）。
- **异步正确性（P1）**：`CommitDetailViewModel.Show` → `ShowAsync`，Diff 在后台加载并加 `_showToken` 竞态防护，快速切换提交时丢弃过期结果；`GetHistory` 改用 `Topological | Time` 排序，修正 rebase / cherry-pick 后分支连线错乱。
- **渲染性能（P2）**：`CommitGraphControl` 跨 lane 贝塞尔按形状缓存为冻结的归一化几何；`CommitGraphBuilder` 改单遍构建；`CommitModel` 的 `Title` / `ShaShort` / `Body` 改为预算字段（绑定访问 O(1)）。
- **健壮性**：`GitHubService` 实现 `IDisposable`、收窄异常捕获、错误文案不再回显整段响应体；`DiscardWorkspaceChanges` 正确处理未跟踪文件；移除 3 处 `await Task.CompletedTask` 死代码；`MainViewModel` 解析 host 改用 `UrlHelper`（消除对具体服务类的依赖）。
- **取舍**：`CommitGraphBuilder` 保留 `List.IndexOf`（多 lane 指向同一 sha 时首匹配语义稳定，lane 数小），仅采纳单遍构建优化。
- **影响文件**：`Helpers/UrlHelper.cs`(新)、`Services/LibGit2GitService.*.cs`(6)、`Services/GitHubService.cs`、`ViewModels/MainViewModel.cs`、`ViewModels/CommitDetailViewModel.cs`、`Models/CommitModel.cs`、`Helpers/CommitGraphBuilder.cs`、`Controls/CommitGraphControl.cs`、`Services/DialogService.cs`。
- **验证**：`dotnet build git可视化.sln` 0 警告 0 错误；`dotnet test GitVisualizer.Tests/GitVisualizer.Tests.csproj` 7/7 通过。

#### 🐛 修复：GitHub 仓库列表加载 401

- **现象**：已登录 GitHub 后，打开「GitHub 仓库」窗口加载失败，状态栏提示「加载失败：GitHub 返回 401」。
- **根因**：`GitHubService.ListMyRepositoriesAsync` 与 `CanAccessAsync` 使用裸 `HttpClient.GetAsync` 发起请求，**未附加 `Authorization: token` 头**。需鉴权的 `/user/repos`、`/repos/{fullName}` 端点因此直接返回 401/404。而登录时的 `/user` 因正确携带 token 而成功，导致「已登录：{用户名}」提示正常、唯独仓库列表失败——这也是该问题易被误判为「登录态丢失」的原因。
- **修复**：改用 `HttpRequestMessage` + 复用既有 `ApplyAuth(req, _token!)` helper，与 `AuthenticateAsync` / `CreateRepositoryAsync` 的鉴权模式对齐（DRY）。
- **影响文件**：`Services/GitHubService.cs`（`ListMyRepositoriesAsync`、`CanAccessAsync`）。
- **验证**：`dotnet build` 0 警告 0 错误；端到端需实机登录后确认仓库列表正常加载。
