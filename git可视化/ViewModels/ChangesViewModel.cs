using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GitVisualizer.Models;
using GitVisualizer.Services;

namespace GitVisualizer.ViewModels;

public partial class ChangesViewModel : ObservableObject
{
    private readonly IDialogService _dialogs;
    private readonly IGitService _git;
    private IRefreshCoordinator? _coordinator;

    public ChangesViewModel(IDialogService dialogs, IGitService git)
    {
        _dialogs = dialogs;
        _git = git;
    }

    /// <summary>由 MainViewModel 构造后回填刷新协调器（DI 循环无法纯构造注入）。</summary>
    public void SetCoordinator(IRefreshCoordinator coordinator) => _coordinator = coordinator;

    [ObservableProperty] private ObservableCollection<FileChangeModel> _staged = new();
    [ObservableProperty] private ObservableCollection<FileChangeModel> _unstaged = new();
    [ObservableProperty] private ObservableCollection<FileChangeModel> _untracked = new();
    [ObservableProperty] private FileChangeModel? _selectedUnstaged;
    [ObservableProperty] private FileChangeModel? _selectedStaged;
    [ObservableProperty] private string _commitMessage = string.Empty;
    [ObservableProperty] private bool _amend;
    [ObservableProperty] private bool _allowEmpty;
    [ObservableProperty] private int _pendingCount;

    /// <summary>仅做 UI 线程赋值，由 MainViewModel.RefreshAllAsync 调用。</summary>
    public void ApplySnapshot(RefreshSnapshot snapshot)
    {
        var status = snapshot.Status;

        // 就地更新三个集合，按 Path 保留选中项；刷新后不丢失用户当前选中的文件。
        var prevStaged = SelectedStaged?.Path;
        var prevUnstaged = SelectedUnstaged?.Path;

        ReplaceAll(Staged, status.Where(IsStaged));
        ReplaceAll(Unstaged, status.Where(IsUnstaged));
        ReplaceAll(Untracked, status.Where(s => s.Group == FileChangeGroup.Untracked));

        if (prevStaged is not null)
            SelectedStaged = Staged.FirstOrDefault(f => f.Path == prevStaged);
        if (prevUnstaged is not null)
            SelectedUnstaged = Unstaged.FirstOrDefault(f => f.Path == prevUnstaged);

        PendingCount = status.Count;
    }

    private static void ReplaceAll<T>(ObservableCollection<T> target, IEnumerable<T> source)
    {
        target.Clear();
        foreach (var item in source) target.Add(item);
    }

    public void Clear()
    {
        Staged.Clear();
        Unstaged.Clear();
        Untracked.Clear();
        CommitMessage = string.Empty;
        Amend = false;
        PendingCount = 0;
    }

    private static bool IsStaged(FileChangeModel s) =>
        s.Group is FileChangeGroup.StagedAdded
                 or FileChangeGroup.StagedModified
                 or FileChangeGroup.StagedDeleted
                 or FileChangeGroup.StagedRenamed;

    private static bool IsUnstaged(FileChangeModel s) =>
        s.Group is FileChangeGroup.Modified
                 or FileChangeGroup.Missing
                 or FileChangeGroup.RenamedInWorkDir
                 or FileChangeGroup.Conflicted;

    [RelayCommand]
    private async Task StageAsync(FileChangeModel? file)
    {
        if (!_git.IsRepositoryOpen) return;
        var paths = (file is null
            ? Unstaged.Select(f => f.Path).Concat(Untracked.Select(f => f.Path))
            : new[] { file.Path }).ToList();
        try
        {
            _git.Stage(paths);
            await (_coordinator?.RefreshAsync() ?? Task.CompletedTask);
        }
        catch (Exception ex) { _dialogs.Error($"暂存失败：{ex.Message}"); }
    }

    [RelayCommand]
    private async Task StageAllAsync()
    {
        if (!_git.IsRepositoryOpen) return;
        try
        {
            _git.StageAll();
            await (_coordinator?.RefreshAsync() ?? Task.CompletedTask);
        }
        catch (Exception ex) { _dialogs.Error($"暂存全部失败：{ex.Message}"); }
    }

    [RelayCommand]
    private async Task UnstageAsync(FileChangeModel? file)
    {
        if (!_git.IsRepositoryOpen) return;
        var paths = (file is null ? Staged.Select(f => f.Path) : new[] { file.Path }).ToList();
        try
        {
            _git.Unstage(paths);
            await (_coordinator?.RefreshAsync() ?? Task.CompletedTask);
        }
        catch (Exception ex) { _dialogs.Error($"取消暂存失败：{ex.Message}"); }
    }

    [RelayCommand]
    private async Task UnstageAllAsync()
    {
        if (!_git.IsRepositoryOpen) return;
        try
        {
            _git.UnstageAll();
            await (_coordinator?.RefreshAsync() ?? Task.CompletedTask);
        }
        catch (Exception ex) { _dialogs.Error($"取消暂存全部失败：{ex.Message}"); }
    }

    [RelayCommand]
    private async Task DiscardAsync(FileChangeModel? file)
    {
        if (!_git.IsRepositoryOpen) return;
        var target = file ?? SelectedUnstaged;
        if (target is null) return;
        if (!_dialogs.ConfirmDanger($"将丢弃 {target.Path} 的未暂存改动，不可恢复。确认？")) return;
        try
        {
            _git.DiscardWorkspaceChanges(new[] { target.Path });
            await (_coordinator?.RefreshAsync() ?? Task.CompletedTask);
        }
        catch (Exception ex) { _dialogs.Error($"丢弃改动失败：{ex.Message}"); }
    }

    [RelayCommand]
    private async Task CleanUntrackedAsync()
    {
        if (!_git.IsRepositoryOpen) return;
        if (Untracked.Count == 0) return;
        if (!_dialogs.ConfirmDanger($"将删除 {Untracked.Count} 个未跟踪文件，不可恢复。确认？")) return;
        try
        {
            _git.RemoveUntrackedFiles();
            await (_coordinator?.RefreshAsync() ?? Task.CompletedTask);
        }
        catch (Exception ex) { _dialogs.Error($"清理失败：{ex.Message}"); }
    }

    [RelayCommand]
    private async Task CommitAsync()
    {
        if (!_git.IsRepositoryOpen) return;
        if (string.IsNullOrWhiteSpace(CommitMessage) && !Amend)
        {
            _dialogs.Inform("提交信息不能为空。");
            return;
        }
        if (Staged.Count == 0 && !AllowEmpty && !Amend)
        {
            _dialogs.Inform("没有已暂存的改动。");
            return;
        }

        // 提交前校验身份：若无配置则弹窗让用户输入
        string? authorName = null;
        string? authorEmail = null;
        try
        {
            var (cfgName, cfgEmail) = _git.GetUserIdentity(ConfigurationLevel.Local);
            if (string.IsNullOrWhiteSpace(cfgName) || string.IsNullOrWhiteSpace(cfgEmail))
            {
                var (globalName, globalEmail) = _git.GetUserIdentity(ConfigurationLevel.Global);
                if (string.IsNullOrWhiteSpace(cfgName)) cfgName = globalName;
                if (string.IsNullOrWhiteSpace(cfgEmail)) cfgEmail = globalEmail;
            }
            if (string.IsNullOrWhiteSpace(cfgName) || string.IsNullOrWhiteSpace(cfgEmail))
            {
                var identity = _dialogs.PromptIdentity(
                    cfgName ?? Environment.UserName,
                    cfgEmail ?? $"{Environment.UserName}@users.noreply.github.com");
                if (identity is null) return; // 用户取消
                (authorName, authorEmail) = identity.Value;
            }
        }
        catch
        {
            // 读取配置失败时也弹窗
            var identity = _dialogs.PromptIdentity(Environment.UserName, "");
            if (identity is null) return;
            (authorName, authorEmail) = identity.Value;
        }

        try
        {
            _git.Commit(CommitMessage.Trim(), authorName, authorEmail, Amend, AllowEmpty);
            CommitMessage = string.Empty;
            Amend = false;
            AllowEmpty = false;
            await (_coordinator?.RefreshAsync() ?? Task.CompletedTask);
        }
        catch (Exception ex)
        {
            _dialogs.Error($"提交失败：{ex.Message}");
        }
    }
}
