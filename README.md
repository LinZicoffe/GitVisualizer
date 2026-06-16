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
│   ├── IGitService.cs              #   Git 操作抽象接口
│   ├── IDialogService.cs           #   对话框抽象接口
│   ├── LibGit2GitService.cs        #   主实现（构造/签名/路径解析）
│   ├── LibGit2GitService.Status.cs #   partial: 状态/暂存/提交
│   ├── LibGit2GitService.History.cs#   partial: 分支/历史/引用
│   ├── LibGit2GitService.Diff.cs   #   partial: Diff/远程/Patch 解析
│   ├── LibGit2GitService.Misc.cs   #   partial: 标签/储藏/重置/配置/摘要
│   ├── GitServiceException.cs      #   异常层次
│   ├── DialogService.cs            #   对话框实现（WinForms + WPF）
│   ├── InputDialogWindow.cs        #   文本输入对话框
│   └── IdentityDialogWindow.cs     #   提交身份对话框
│
├── ViewModels/                     # MVVM ViewModel 层
│   ├── ViewModelBase.cs            #   基类（IsBusy / StatusMessage）
│   ├── MainViewModel.cs            #   主 VM：仓库生命周期 + 异步刷新调度
│   ├── RepositorySidebarViewModel.cs#   侧边栏：分支/远程/标签/储藏
│   ├── HistoryViewModel.cs         #   历史列表 + 过滤 + 重置/Revert
│   ├── ChangesViewModel.cs         #   三栏变更 + 提交
│   └── CommitDetailViewModel.cs    #   提交详情 + 文件 Diff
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
    ├── CommitGraphBuilder.cs       #   Lane 分配算法（拓扑排序）
    ├── Converters.cs               #   XAML 值转换器 + Lane 配色
    └── Humanizer.cs                #   相对时间 / 短 SHA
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
  ├── IDialogService → DialogService        (单例)
  ├── IGitService    → LibGit2GitService    (单例)
  ├── MainViewModel                        (单例，注入上述服务 + 所有子 VM)
  ├── RepositorySidebarViewModel            (单例，注入 IDialogService + IGitService)
  ├── HistoryViewModel                     (同上)
  ├── ChangesViewModel                     (同上)
  ├── CommitDetailViewModel                (同上)
  └── MainWindow                           (单例)
```

`IGitService` 为单例——打开新仓库时内部自动 `Close()` 旧实例，避免非托管资源泄漏。

### 异步刷新模式

`MainViewModel.RefreshAllAsync()` 采用两阶段模式：

```
┌─ Phase 1: Task.Run (后台线程) ────────────────────────┐
│  git.Summarize()          ← 仓库摘要                   │
│  git.GetBranches()        ← 分支列表                   │
│  git.GetHistory()         ← 提交历史 + Lane 图构建      │
│  git.GetStatus()          ← 工作区状态                 │
│  git.GetTags/Stashes/...  ← 其他只读数据               │
│  → 打包成 RefreshSnapshot                              │
└────────────────────────────────────────────────────────┘
                         ↓ await
┌─ Phase 2: UI 线程 ────────────────────────────────────┐
│  Repository = snapshot.Info                            │
│  Sidebar.ApplySnapshot(snapshot)                       │
│  History.ApplySnapshot(snapshot)                       │
│  Changes.ApplySnapshot(snapshot)                       │
│  CommitDetail.Clear()                                  │
└────────────────────────────────────────────────────────┘
```

这样所有 Git I/O 和计算在后台线程执行，UI 线程仅做集合赋值，大仓库也不会卡顿。

### Git 操作抽象

`IGitService` 接口完整定义了所有 Git 操作，ViewModel 不直接依赖 LibGit2Sharp，便于未来替换为 CLI 实现或 Mock 测试。

### 提交图渲染

`CommitGraphControl` 继承 `FrameworkElement`，通过 `OnRender` 直接使用 `DrawingContext` 绘制：
- Lane 分配由 `CommitGraphBuilder` 完成（拓扑排序）
- 节点间用贝塞尔曲线连接（分支合并/分叉）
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
- `DiscardWorkspaceChanges` 收集所有失败路径，不再静默吞异常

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

### 2026-06-16

#### 🐛 修复：GitHub 仓库列表加载 401

- **现象**：已登录 GitHub 后，打开「GitHub 仓库」窗口加载失败，状态栏提示「加载失败：GitHub 返回 401」。
- **根因**：`GitHubService.ListMyRepositoriesAsync` 与 `CanAccessAsync` 使用裸 `HttpClient.GetAsync` 发起请求，**未附加 `Authorization: token` 头**。需鉴权的 `/user/repos`、`/repos/{fullName}` 端点因此直接返回 401/404。而登录时的 `/user` 因正确携带 token 而成功，导致「已登录：{用户名}」提示正常、唯独仓库列表失败——这也是该问题易被误判为「登录态丢失」的原因。
- **修复**：改用 `HttpRequestMessage` + 复用既有 `ApplyAuth(req, _token!)` helper，与 `AuthenticateAsync` / `CreateRepositoryAsync` 的鉴权模式对齐（DRY）。
- **影响文件**：`Services/GitHubService.cs`（`ListMyRepositoriesAsync`、`CanAccessAsync`）。
- **验证**：`dotnet build` 0 警告 0 错误；端到端需实机登录后确认仓库列表正常加载。
