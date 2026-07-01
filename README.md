# Git 可视化（GitVisualizer）

<p align="center">
  <img src="git可视化/Assets/icon.ico" width="96" alt="GitVisualizer" />
</p>

<p align="center">
  <strong>纯 .NET 实现的 Windows 桌面 Git 图形客户端</strong><br />
  无需安装 Git CLI · 自绘提交历史图 · 暗色主题 · MIT 开源
</p>

<p align="center">
  <img src="https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet" alt=".NET 8" />
  <img src="https://img.shields.io/badge/WPF-Windows-blue?logo=windows" alt="WPF" />
  <img src="https://img.shields.io/badge/LibGit2Sharp-0.31.0-orange" alt="LibGit2Sharp" />
  <img src="https://img.shields.io/badge/license-MIT-green" alt="MIT License" />
</p>

---

## ✨ 功能特性

| 模块 | 功能 |
|------|------|
| **仓库管理** | 打开本地仓库、克隆远程仓库（HTTPS）、初始化新仓库 |
| **状态与暂存** | 三栏式变更视图（未跟踪 / 已修改 / 已暂存），单文件或批量暂存/取消暂存，丢弃改动，清理未跟踪文件 |
| **提交** | 提交信息输入、Amend 上一提交、允许空提交、提交前身份校验 |
| **分支** | 列出本地/远程分支、创建/删除/切换分支、显示 upstream 跟踪与 ahead/behind |
| **标签** | 列出标签、创建轻量/附注标签、删除标签 |
| **历史浏览** | 拓扑排序提交时间线、**自绘 Lane 分支图**（贝塞尔曲线可视化分支/合并）、按 SHA/作者/标题过滤、Ref decorate |
| **差异比较** | 提交 vs 父提交 Diff、行级着色（增/删/上下文/Hunk 头） |
| **撤销/重置** | Revert 提交、Soft/Mixed/Hard 重置（破坏性操作二次确认） |
| **远程协作** | Fetch / Pull / Push、远程仓库管理（增删改 URL）、GitHub 仓库浏览与克隆 |
| **储藏** | 列出储藏条目 |
| **UI** | WPF-UI 4 暗色主题、Mica 背景特效、PerMonitorV2 高 DPI、深色标题栏 |

---

## 🚀 快速开始

### 方式一：下载安装包（推荐）

从 [Releases](../../releases) 页面下载最新版本 `GitVisualizer_v*.exe`，双击安装即可。

安装包为 .NET 8 **自包含**发布，无需额外安装 .NET 运行时或 Git CLI。

### 方式二：从源码构建

**环境要求：**
- Windows 10 1809+ 或 Windows 11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Visual Studio 2022 17.8+（可选）

```bash
# 克隆仓库
git clone https://github.com/<username>/GitVisualizer.git
cd GitVisualizer

# 构建
dotnet build git可视化.sln -c Release

# 运行
dotnet run --project git可视化/git可视化.csproj
```

---

## 📦 制作安装包

本项目使用 [Inno Setup 6](https://jrsoftware.org/isdl.php) 打包。

```bash
# 1. 发布自包含应用
dotnet publish git可视化/git可视化.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true

# 2. 编译安装包（需安装 Inno Setup 6）
ISCC.exe setup.iss
```

安装包输出到 `Output/` 目录。详细步骤见 [打包教程.md](打包教程.md)。

---

## 🛠 技术栈

| 技术 | 用途 |
|------|------|
| [.NET 8](https://dotnet.microsoft.com/) | 运行时 |
| [WPF](https://github.com/dotnet/wpf) | UI 框架 |
| [WPF-UI](https://github.com/lepoco/wpfui) 4.3.0 | Fluent / Mica 控件库 · 暗色主题 |
| [LibGit2Sharp](https://github.com/libgit2/libgit2sharp) 0.31.0 | Git 底层操作（纯 .NET，内置 libgit2） |
| [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/Mvvm) 8.3.2 | MVVM 框架（Source Generator） |
| [Microsoft.Extensions.DependencyInjection](https://nuget.org/packages/Microsoft.Extensions.DependencyInjection) 8.0.1 | DI 容器 |

---

## 🏗 架构设计

### MVVM + 依赖注入

全部组件通过 `Microsoft.Extensions.DependencyInjection` 管理，统一注册为 Singleton（单仓库上下文）。核心接口：

| 接口 | 职责 |
|------|------|
| `IGitService` | 本地 Git 操作（核心抽象，`IDisposable`） |
| `IDialogService` | 对话框：Confirm / Error / Prompt / 仓库选择 |
| `IGitHubService` | GitHub REST API（登录、仓库浏览、克隆） |
| `ICredentialStore` | HTTPS 凭据存储（线程安全，`IDisposable`） |
| `IRefreshCoordinator` | 刷新协调（子 ViewModel 通过它请求刷新，解耦父 VM） |

**设计原则：**
- ViewModel 不直接依赖 LibGit2Sharp，通过 `IGitService` 接口操作
- ViewModel 不 `new Window`，窗口创建下沉到 `IDialogService`
- 子 VM 通过接口与消息（`IMessenger`）反向通信，不持有父 VM 引用
- 破坏性操作（Hard Reset / 删除分支 / 清未跟踪 / 丢弃改动）经二次确认
- 远程 URL 强制 HTTPS 校验 + 异常消息脱敏

### 异步刷新模式

```
Phase 1（后台 Task.Run）：Git I/O + Lane 图构建 → 打包 RefreshSnapshot
Phase 2（UI 线程）：仅做集合赋值（ApplySnapshot）
```

大仓库不卡顿。仓库切换代际令牌（`_repoGeneration`）防止旧快照覆盖新数据。

### 线程安全

libgit2 `Repository` 非线程安全。所有访问包在可重入 `lock (_repoLock)` 内，防止并发崩溃/索引损坏。应用关闭时 `Monitor.TryEnter` 超时兜底，不阻塞进程退出。

### 自绘提交图

`CommitGraphControl` 通过 `OnRender` + `DrawingContext` 直接绘制：
- Lane 分配：拓扑 + Time 排序，单遍构建
- 节点间贝塞尔曲线连接（分支合并/分叉可视化）
- 几何/画笔冻结缓存 + 视口虚拟化

---

## 📁 项目结构

```
GitVisualizer/
├── git可视化.sln                      # 解决方案文件
├── README.md
├── LICENSE                            # MIT 许可证
├── setup.iss                          # Inno Setup 安装包脚本
├── 打包教程.md                         # 安装包制作指南
├── GenerateIcon.ps1                   # 图标生成脚本
│
├── git可视化/                          # 主项目
│   ├── App.xaml / App.xaml.cs         # 入口 + DI 容器
│   ├── MainWindow.xaml / .cs          # 主窗口（FluentWindow）
│   ├── Models/                        # 数据模型（不可变 record 风格）
│   ├── Services/                      # 服务层（IGitService / IGitHubService / ...）
│   ├── ViewModels/                    # MVVM ViewModel 层
│   ├── Views/                         # XAML 视图
│   ├── Controls/                      # 自定义控件（CommitGraphControl）
│   ├── Helpers/                       # 辅助工具（CommitGraphBuilder / UrlHelper / ...）
│   └── Messages/                      # VM 间解耦消息（IMessenger）
│
└── GitVisualizer.Tests/               # 单元测试（xUnit）
```

---

## 🧩 开发指南

### 添加新的 Git 操作

1. 在 `IGitService.cs` 接口中添加方法签名
2. 在 `LibGit2GitService.*.cs` 对应的 partial 文件中实现（按职责归属表）
3. 在相关 ViewModel 中添加 `[RelayCommand]` 命令
4. 在 View XAML 中绑定命令

### 添加新的 ViewModel

```csharp
public partial class MyViewModel : ObservableObject
{
    [ObservableProperty] private string _myProperty = string.Empty;

    [RelayCommand]
    private async Task DoSomethingAsync()
    {
        // ...
    }
}
```

在 `App.xaml.cs` 注册：
```csharp
services.AddSingleton<MyViewModel>();
```

---

## 📄 许可证

本项目采用 [MIT 许可证](LICENSE) —— 最宽松的开源协议，允许自由使用、修改、分发和商用。

---

## 📝 参考文档

- [Git 操作清单文档](Git操作清单文档.md) — Git 操作分类与 LibGit2Sharp API 映射
- [打包教程](打包教程.md) — Inno Setup 安装包制作指南

---

## 🙏 致谢

- [LibGit2Sharp](https://github.com/libgit2/libgit2sharp) — 使 .NET 无需 Git CLI 即可操作仓库
- [WPF-UI](https://github.com/lepoco/wpfui) — 优秀的 Fluent Design WPF 控件库
- [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/Mvvm) — 现代化的 MVVM 源生成器
