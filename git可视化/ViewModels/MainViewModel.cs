using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using GitVisualizer.Helpers;
using GitVisualizer.Messages;
using GitVisualizer.Models;
using GitVisualizer.Services;

namespace GitVisualizer.ViewModels;

/// <summary>
/// 主协调器 ViewModel。负责仓库生命周期（Open/Clone/Init）、刷新分发、
/// GitHub 登录与远程操作的 UI 包装。
/// <para>B 阶段架构整改后：
/// <list type="bullet">
/// <item>实现 <see cref="IRefreshCoordinator"/> 与 <see cref="IRemoteManagerHost"/>，
///   子 VM 经接口请求刷新/远程操作，不再反向持有本类（消除 P1-2 双向强耦合）。</item>
/// <item>远程网络细节移至 <see cref="IRemoteOperationsService"/>，本类仅保留 UI 薄包装
///   （IsBusy/StatusText/凭据危险确认/Refresh），回归协调器职责（消除 P1-3 God Object）。</item>
/// <item>提交选中经 <see cref="CommitSelectedMessage"/> 广播，远程管理请求经
///   <see cref="OpenRemoteManagerRequestedMessage"/> 广播，由本类订阅。</item>
/// </list></para>
/// </summary>
public partial class MainViewModel : ObservableObject, IRefreshCoordinator, IRemoteManagerHost,
    IRecipient<CommitSelectedMessage>, IRecipient<OpenRemoteManagerRequestedMessage>, IDisposable
{
    private readonly IDialogService _dialogs;
    private readonly IGitService _git;
    private readonly IGitHubService _github;
    private readonly IRemoteOperationsService _remote;
    private readonly IMessenger _messenger;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    // P0-3：应用级取消令牌。App.OnExit 时 Cancel()，所有长跑操作（Clone/Fetch/Pull/Push/Refresh）
    // 通过 CancellationToken 响应，避免后台任务访问已 Dispose 的 _repo 导致崩溃。
    private readonly CancellationTokenSource _appCts = new();

    // P1-1：仓库切换代际令牌。Open/Clone/Init 时自增；后台任务回 UI 前若代际已变则丢弃快照，
    // 避免用户在等待期间切换仓库后被旧结果覆盖。
    private long _repoGeneration;

    private int _disposed;

    /// <summary>暴露给子 ViewModel 与 App 关闭流程的取消令牌。</summary>
    public CancellationToken CancellationToken => _appCts.Token;

    public MainViewModel(
        IDialogService dialogs,
        IGitService git,
        IGitHubService github,
        IRemoteOperationsService remote,
        IMessenger messenger,
        GitHubLoginViewModel gitHubLogin,
        RepositorySidebarViewModel repositorySidebar,
        HistoryViewModel history,
        ChangesViewModel changes,
        CommitDetailViewModel commitDetail)
    {
        _dialogs = dialogs;
        _git = git;
        _github = github;
        _remote = remote;
        _messenger = messenger;
        GitHub = gitHubLogin;
        Sidebar = repositorySidebar;
        History = history;
        Changes = changes;
        CommitDetail = commitDetail;

        // B 阶段：回填协调器（类型为接口，解除子 VM 对具体 MainViewModel 的耦合，P1-2）。
        history.SetCoordinator(this);
        changes.SetCoordinator(this);
        repositorySidebar.SetCoordinator(this, _remote);

        // 订阅子 VM 广播的消息（提交选中、远程管理请求）
        _messenger.RegisterAll(this);
    }

    public RepositorySidebarViewModel Sidebar { get; }
    public HistoryViewModel History { get; }
    public ChangesViewModel Changes { get; }
    public CommitDetailViewModel CommitDetail { get; }
    public GitHubLoginViewModel GitHub { get; }

    [ObservableProperty] private RepositoryInfo? _repository;
    [ObservableProperty] private string _windowTitle = "Git 可视化";
    [ObservableProperty] private bool _hasRepository;
    [ObservableProperty] private string _statusText = "请打开或克隆一个 Git 仓库";
    [ObservableProperty] private bool _isBusy;

    partial void OnRepositoryChanged(RepositoryInfo? value)
    {
        HasRepository = value is not null;
        WindowTitle = value is null
            ? "Git 可视化"
            : $"Git 可视化 — {value.Name}";
        StatusText = value is null
            ? "未打开仓库"
            : $"分支 {value.HeadBranch ?? "(detached)"} · {value.PendingChanges} 改动 · {value.BranchCount} 分支";
    }

    [RelayCommand]
    public async Task OpenRepositoryAsync()
    {
        var path = _dialogs.PickFolder("选择要打开的 Git 仓库根目录");
        if (string.IsNullOrEmpty(path)) return;

        var gen = ++_repoGeneration;
        try
        {
            // Open 内含 Summarize（全工作区扫描），大仓库会阻塞 UI，故放后台
            var info = await Task.Run(() => _git.Open(path));
            // P1-1：等待期间用户切换了仓库，丢弃此结果
            if (gen != _repoGeneration) return;
            Repository = info;
            await RefreshAllAsync();
        }
        catch (OperationCanceledException) { /* 关闭/取消：静默 */ }
        catch (Exception ex)
        {
            _dialogs.Error($"打开失败：{ex.Message}");
        }
    }

    [RelayCommand]
    public async Task CloneRepositoryAsync()
    {
        var url = _dialogs.Prompt("请输入远程仓库 URL：");
        if (string.IsNullOrWhiteSpace(url)) return;
        var dest = _dialogs.PickFolder("选择克隆到的父目录");
        if (string.IsNullOrEmpty(dest)) return;

        var name = System.IO.Path.GetFileNameWithoutExtension(url.TrimEnd('/').TrimEnd('\\'));
        if (string.IsNullOrEmpty(name)) name = "repo";
        var targetPath = System.IO.Path.Combine(dest, name);
        if (System.IO.Directory.Exists(targetPath) && System.IO.Directory.EnumerateFileSystemEntries(targetPath).Any())
        {
            _dialogs.Error($"目标目录非空：{targetPath}");
            return;
        }

        // 后台执行 Clone：底层 Repository.Clone 阻塞，大仓库会冻结 UI 数分钟。
        // 进度经 Progress<T> 回到 UI 线程更新 StatusText（与 CloneFromGitHubAsync 一致）。
        var gen = ++_repoGeneration;
        IsBusy = true;
        try
        {
            StatusText = "正在克隆…";
            var progress = new Progress<string>(msg => StatusText = msg);
            var info = await Task.Run(() => _git.Clone(url, targetPath, null, null, progress, CancellationToken));
            // P1-1：等待期间用户切换了仓库，丢弃此结果
            if (gen != _repoGeneration) return;
            Repository = info;
            await RefreshAllAsync();
            _dialogs.Inform($"克隆成功：{info.Path}");
        }
        catch (OperationCanceledException) { /* 关闭/取消：静默 */ }
        catch (Exception ex)
        {
            // 错误消息脱敏：LibGit2Sharp 传输错误常含完整 URL，可能内嵌凭据
            _dialogs.Error($"克隆失败：{UrlHelper.RedactUrl(ex.Message)}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public async Task InitRepositoryAsync()
    {
        var path = _dialogs.PickFolder("选择要在哪里初始化新仓库");
        if (string.IsNullOrEmpty(path)) return;

        var gen = ++_repoGeneration;
        try
        {
            // Init 内部 Directory.CreateDirectory + Repository.Init + Open，统一放后台避免阻塞 UI
            var info = await Task.Run(() => _git.Init(path));
            if (gen != _repoGeneration) return;
            Repository = info;
            await RefreshAllAsync();
            _dialogs.Inform($"已初始化空仓库：{info.Path}");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _dialogs.Error($"初始化失败：{ex.Message}");
        }
    }

    [RelayCommand]
    public async Task RefreshAsync()
    {
        await RefreshAllAsync();
    }

    /// <summary>
    /// IRefreshCoordinator 显式实现：供子 VM 经接口请求刷新，保留 await 语义。
    /// 与无参 <see cref="RefreshAsync"/> 命令共用底层 RefreshAllAsync。
    /// </summary>
    Task IRefreshCoordinator.RefreshAsync(CancellationToken cancellationToken)
        => RefreshAllAsync(cancellationToken);

    /// <summary>
    /// 统一刷新入口：在后台线程做所有 Git I/O 和数据计算，
    /// 回到 UI 线程后分别交给各子 ViewModel 的 ApplySnapshot 赋值。
    /// </summary>
    public async Task RefreshAllAsync(CancellationToken cancellationToken = default)
    {
        // 未传入 CT 时使用应用级取消令牌（与 Clone/Fetch 等保持一致的取消语义）
        var ct = cancellationToken == default ? CancellationToken : cancellationToken;
        if (!_git.IsRepositoryOpen)
        {
            Repository = null;
            return;
        }

        // 串行化刷新：避免快速重复触发时多个后台快照并发、交叉赋值导致显示旧数据。
        await _refreshLock.WaitAsync();
        IsBusy = true;
        try
        {
            // 捕获主 VM 数据（过滤器等），在 Task.Run 内只读使用
            var historyFilter = History.Filter;
            var historyMaxRows = History.MaxRows;
            // P1-1：捕获刷新发起时的代际，Phase 2 赋值前校验
            var gen = _repoGeneration;

            // Phase 1：后台线程 —— 所有 Git 读取 + 纯计算
            var snapshot = await Task.Run(() =>
            {
                // P1：先取工作区状态（一次全量 RetrieveStatus 扫描），再把计数复用给 Summarize，
                // 避免原先 Summarize 与 GetStatus 各扫一遍导致大仓库刷新时双倍磁盘 IO。
                var status = _git.GetStatus();
                var info = _git.Summarize(status.Count);

                // Sidebar
                var branches = _git.GetBranches().ToList();
                var tags = _git.GetTags();
                var stashes = _git.GetStashes();
                var remotes = _git.GetRemotes();

                // History
                var commits = _git.GetHistory(historyMaxRows).ToList();
                if (!string.IsNullOrWhiteSpace(historyFilter))
                {
                    var f = historyFilter.Trim();
                    commits = commits.Where(c =>
                        c.Title.Contains(f, StringComparison.OrdinalIgnoreCase)
                        || c.AuthorName.Contains(f, StringComparison.OrdinalIgnoreCase)
                        || c.Sha.StartsWith(f, StringComparison.OrdinalIgnoreCase)).ToList();
                }
                var decorations = _git.GetRefDecorations();
                foreach (var c in commits)
                    c.Refs = decorations.TryGetValue(c.Sha, out var refs) ? refs : Array.Empty<string>();
                var graphNodes = Helpers.CommitGraphBuilder.Build(commits);

                return new RefreshSnapshot(
                    info,
                    branches,
                    tags,
                    stashes,
                    remotes,
                    status,
                    commits,
                    graphNodes
                );
            });

            // Phase 2：UI 线程 —— 属性赋值
            // P1-1：刷新期间用户切换了仓库，丢弃此快照（避免显示已关闭仓库的旧数据）
            if (gen != _repoGeneration) return;
            Repository = snapshot.Info;
            Sidebar.ApplySnapshot(snapshot);
            Changes.ApplySnapshot(snapshot);
            History.ApplySnapshot(snapshot);
            CommitDetail.Clear();
        }
        catch (OperationCanceledException) { /* 关闭/取消：静默 */ }
        catch (Exception ex)
        {
            _dialogs.Error($"刷新失败：{ex.Message}");
        }
        finally
        {
            IsBusy = false;
            _refreshLock.Release();
        }
    }

    /// <summary>
    /// B2 改造：接收 History 广播的提交选中消息，转发给 CommitDetail 加载详情。
    /// 替代原 SelectCommit(CommitModel) 的父级中转方法。
    /// fire-and-forget：竞态防护与异常处理在 ShowAsync 内完成（_showToken）。
    /// </summary>
    public void Receive(CommitSelectedMessage message)
    {
        _ = CommitDetail.ShowAsync(message.Value);
    }

    /// <summary>B 阶段：接收 Sidebar 的远程管理请求，打开对话框。
    /// async void 的异常不会回传到 IMessenger，而是冒泡到 DispatcherUnhandledException 导致进程崩溃，
    /// 故必须在此兜底（修正原先「异常会被 Messenger 捕获」的错误假设）。</summary>
    public async void Receive(OpenRemoteManagerRequestedMessage message)
    {
        try
        {
            await OpenRemoteManagerAsync();
        }
        catch (OperationCanceledException) { /* 关闭/取消：静默 */ }
        catch (Exception ex)
        {
            _dialogs.Error($"打开远程管理失败：{UrlHelper.RedactUrl(ex.Message)}");
        }
    }

    // ── 远程网络操作（迭代2）──
    // B3 改造：网络细节移至 IRemoteOperationsService，以下为 UI 薄包装
    // （IsBusy/StatusText/凭据危险确认/Refresh），供 IRemoteManagerHost 与本类命令调用。

    /// <summary>抓取远程仓库。UI 包装：IsBusy + 进度 + 刷新（IRemoteManagerHost 实现）。</summary>
    public async Task FetchAsync(string remoteName)
    {
        if (!_git.IsRepositoryOpen) return;
        IsBusy = true;
        try
        {
            var progress = new Progress<string>(msg => StatusText = msg);
            await _remote.FetchAsync(remoteName, prune: false, progress, CancellationToken);
            await RefreshAllAsync();
            StatusText = $"已抓取 {remoteName}。";
        }
        catch (OperationCanceledException) { /* 关闭/取消：静默 */ }
        catch (Exception ex)
        {
            _dialogs.Error($"抓取失败：{UrlHelper.RedactUrl(ex.Message)}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>推送当前分支。UI 包装：含危险确认（IRemoteManagerHost 实现不传 force）。</summary>
    public async Task PushAsync(string remoteName)
    {
        if (!_git.IsRepositoryOpen) return;
        IsBusy = true;
        try
        {
            var progress = new Progress<string>(msg => StatusText = msg);
            await _remote.PushAsync(remoteName, branchName: null, force: false, progress, CancellationToken);
            await RefreshAllAsync();
            StatusText = $"已推送至 {remoteName}。";
        }
        catch (OperationCanceledException) { /* 关闭/取消：静默 */ }
        catch (Exception ex)
        {
            _dialogs.Error($"推送失败：{UrlHelper.RedactUrl(ex.Message)}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>IRemoteManagerHost.RefreshAsync：触发完整刷新。</summary>
    Task IRemoteManagerHost.RefreshAsync() => RefreshAllAsync();

    /// <summary>打开远程管理对话框。经 IRemoteManagerHost 回调本类的 UI 包装方法。</summary>
    [RelayCommand]
    public async Task OpenRemoteManagerAsync()
    {
        if (!_git.IsRepositoryOpen) return;
        await _remote.OpenRemoteManagerAsync(this);
    }

    // ── GitHub 集成（账号登录 + 仓库管理）──

    /// <summary>打开 GitHub 登录对话框。</summary>
    [RelayCommand]
    public async Task GitHubLoginAsync()
    {
        await GitHub.LoginViaDialogAsync();
    }

    /// <summary>登出 GitHub。</summary>
    [RelayCommand]
    public void GitHubSignOut()
    {
        if (_dialogs.Confirm("确认登出 GitHub？将清除本次会话的凭据。"))
            GitHub.SignOut();
    }

    /// <summary>打开 GitHub 仓库浏览/创建/克隆对话框。</summary>
    [RelayCommand]
    public async Task OpenGitHubBrowserAsync()
    {
        if (!_github.IsAuthenticated)
        {
            var ok = await GitHub.LoginViaDialogAsync();
            if (!ok) return;
        }

        await _remote.OpenGitHubBrowserAsync(CloneFromGitHubAsync);
    }

    /// <summary>从 GitHub 仓库克隆到本地（复用现有 Clone 逻辑）。</summary>
    public async Task CloneFromGitHubAsync(GitHubRepository repo)
    {
        var dest = _dialogs.PickFolder($"选择克隆 {repo.Name} 到哪个父目录");
        if (string.IsNullOrEmpty(dest)) return;

        var targetPath = System.IO.Path.Combine(dest, repo.Name);
        if (System.IO.Directory.Exists(targetPath)
            && System.IO.Directory.EnumerateFileSystemEntries(targetPath).Any())
        {
            _dialogs.Error($"目标目录非空：{targetPath}");
            return;
        }

        var gen = ++_repoGeneration;
        try
        {
            StatusText = $"正在从 GitHub 克隆 {repo.FullName}…";
            IsBusy = true;
            // 凭据已在登录时存入 store，Clone 走 LibGit2Sharp 时自动复用
            var info = await Task.Run(() => _git.Clone(repo.CloneUrl, targetPath, repo.DefaultBranch, null, null, CancellationToken));
            // P1-1：等待期间用户切换了仓库，丢弃此结果
            if (gen != _repoGeneration) return;
            Repository = info;
            await RefreshAllAsync();
            _dialogs.Inform($"克隆成功：{info.Path}");
        }
        catch (OperationCanceledException) { /* 关闭/取消：静默 */ }
        catch (Exception ex)
        {
            _dialogs.Error($"克隆失败：{UrlHelper.RedactUrl(ex.Message)}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// P0-3：应用关闭时由 App.OnExit 调用。先取消所有长跑操作（CT 传播到 Clone/Fetch/Pull/Push/
    /// GitHub HTTP），再释放刷新锁。取消是协作式的——已在 libgit2 native 调用中的操作按保守策略
    /// 不会中途打断（避免损 .git），但其后的 UI 续作会丢弃。
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1) return;
        // 注销 Messenger：避免本对象被弱引用持有导致的延迟回调
        _messenger.UnregisterAll(this);
        try { _appCts.Cancel(); } catch { /* 已 Dispose 则跳过 */ }
        _appCts.Dispose();
        _refreshLock.Dispose();
        GC.SuppressFinalize(this);
    }
}

/// <summary>
/// RefreshAllAsync 产生的数据快照，由各子 ViewModel 的 ApplySnapshot 消费。
/// 所有数据均在后台线程计算完成，UI 线程仅做集合赋值。
/// </summary>
public sealed class RefreshSnapshot
{
    public RepositoryInfo Info { get; }
    public IReadOnlyList<BranchModel> Branches { get; }
    public IReadOnlyList<TagModel> Tags { get; }
    public IReadOnlyList<StashModel> Stashes { get; }
    public IReadOnlyList<RemoteInfo> Remotes { get; }
    public IReadOnlyList<FileChangeModel> Status { get; }
    public IReadOnlyList<CommitModel> Commits { get; }
    public IReadOnlyList<Models.CommitGraphNode> GraphNodes { get; }

    public RefreshSnapshot(
        RepositoryInfo info,
        IReadOnlyList<BranchModel> branches,
        IReadOnlyList<TagModel> tags,
        IReadOnlyList<StashModel> stashes,
        IReadOnlyList<RemoteInfo> remotes,
        IReadOnlyList<FileChangeModel> status,
        IReadOnlyList<CommitModel> commits,
        IReadOnlyList<Models.CommitGraphNode> graphNodes)
    {
        Info = info;
        Branches = branches;
        Tags = tags;
        Stashes = stashes;
        Remotes = remotes;
        Status = status;
        Commits = commits;
        GraphNodes = graphNodes;
    }
}
