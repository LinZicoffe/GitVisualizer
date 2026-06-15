using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using git可视化.Models;
using git可视化.Services;

namespace git可视化.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly IDialogService _dialogs;
    private readonly IGitService _git;

    public MainViewModel(
        IDialogService dialogs,
        IGitService git,
        RepositorySidebarViewModel repositorySidebar,
        HistoryViewModel history,
        ChangesViewModel changes,
        CommitDetailViewModel commitDetail)
    {
        _dialogs = dialogs;
        _git = git;
        Sidebar = repositorySidebar;
        History = history;
        Changes = changes;
        CommitDetail = commitDetail;
    }

    public RepositorySidebarViewModel Sidebar { get; }
    public HistoryViewModel History { get; }
    public ChangesViewModel Changes { get; }
    public CommitDetailViewModel CommitDetail { get; }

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

        try
        {
            var info = _git.Open(path);
            Repository = info;
            await RefreshAllAsync();
        }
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

        try
        {
            StatusText = "正在克隆…";
            var info = _git.Clone(url, targetPath);
            Repository = info;
            await RefreshAllAsync();
            _dialogs.Inform($"克隆成功：{info.Path}");
        }
        catch (Exception ex)
        {
            _dialogs.Error($"克隆失败：{ex.Message}");
        }
    }

    [RelayCommand]
    public async Task InitRepositoryAsync()
    {
        var path = _dialogs.PickFolder("选择要在哪里初始化新仓库");
        if (string.IsNullOrEmpty(path)) return;

        try
        {
            var info = _git.Init(path);
            Repository = info;
            await RefreshAllAsync();
            _dialogs.Inform($"已初始化空仓库：{info.Path}");
        }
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
    /// 统一刷新入口：在后台线程做所有 Git I/O 和数据计算，
    /// 回到 UI 线程后分别交给各子 ViewModel 的 ApplySnapshot 赋值。
    /// </summary>
    public async Task RefreshAllAsync()
    {
        if (!_git.IsRepositoryOpen)
        {
            Repository = null;
            return;
        }

        IsBusy = true;
        try
        {
            // 捕获主 VM 数据（过滤器等），在 Task.Run 内只读使用
            var historyFilter = History.Filter;
            var historyMaxRows = History.MaxRows;

            // Phase 1：后台线程 —— 所有 Git 读取 + 纯计算
            var snapshot = await Task.Run(() =>
            {
                var info = _git.Summarize();

                // Sidebar
                var branches = _git.GetBranches().ToList();
                var tags = _git.GetTags();
                var stashes = _git.GetStashes();
                var remotes = _git.GetRemotes();

                // Changes
                var status = _git.GetStatus();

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
            Repository = snapshot.Info;
            Sidebar.ApplySnapshot(snapshot);
            Changes.ApplySnapshot(snapshot);
            History.ApplySnapshot(snapshot);
            CommitDetail.Clear();
        }
        catch (Exception ex)
        {
            _dialogs.Error($"刷新失败：{ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void SelectCommit(CommitModel commit)
    {
        CommitDetail.Show(commit);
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
