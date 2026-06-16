using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GitVisualizer.Models;
using GitVisualizer.Services;

namespace GitVisualizer.ViewModels;

public partial class RepositorySidebarViewModel : ObservableObject
{
    private readonly IDialogService _dialogs;
    private readonly IGitService _git;
    private MainViewModel? _parent;

    public RepositorySidebarViewModel(IDialogService dialogs, IGitService git)
    {
        _dialogs = dialogs;
        _git = git;
    }

    public void SetParent(MainViewModel parent) => _parent = parent;

    [ObservableProperty] private ObservableCollection<BranchModel> _branches = new();
    [ObservableProperty] private ObservableCollection<BranchModel> _remoteBranches = new();
    [ObservableProperty] private ObservableCollection<TagModel> _tags = new();
    [ObservableProperty] private ObservableCollection<StashModel> _stashes = new();
    [ObservableProperty] private ObservableCollection<RemoteInfo> _remotes = new();
    [ObservableProperty] private BranchModel? _selectedBranch;
    [ObservableProperty] private bool _branchesExpanded = true;
    [ObservableProperty] private bool _remotesExpanded = true;
    [ObservableProperty] private bool _tagsExpanded;
    [ObservableProperty] private bool _stashesExpanded;

    /// <summary>仅做 UI 线程属性赋值，由 MainViewModel.RefreshAllAsync 调用。</summary>
    public void ApplySnapshot(RefreshSnapshot snapshot)
    {
        // 就地更新集合，保留选中与展开状态
        ReplaceAll(Branches, snapshot.Branches.Where(b => !b.IsRemote));
        ReplaceAll(RemoteBranches, snapshot.Branches.Where(b => b.IsRemote));
        ReplaceAll(Tags, snapshot.Tags);
        ReplaceAll(Stashes, snapshot.Stashes);
        ReplaceAll(Remotes, snapshot.Remotes);
        SelectedBranch = Branches.FirstOrDefault(b => b.IsHead);
    }

    public void Clear()
    {
        Branches.Clear();
        RemoteBranches.Clear();
        Tags.Clear();
        Stashes.Clear();
        Remotes.Clear();
        SelectedBranch = null;
    }

    [RelayCommand]
    private async Task CheckoutAsync(BranchModel? branch)
    {
        if (branch is null || !_git.IsRepositoryOpen) return;
        try
        {
            _git.Checkout(branch.DisplayName);
            await (_parent?.RefreshAllAsync() ?? Task.CompletedTask);
        }
        catch (Exception ex)
        {
            _dialogs.Error($"切换失败：{ex.Message}");
        }
    }

    [RelayCommand]
    private async Task CreateBranchAsync()
    {
        if (!_git.IsRepositoryOpen) return;
        var name = _dialogs.Prompt("请输入新分支名：");
        if (string.IsNullOrWhiteSpace(name)) return;
        try
        {
            _git.CreateBranch(name.Trim());
            await (_parent?.RefreshAllAsync() ?? Task.CompletedTask);
        }
        catch (Exception ex)
        {
            _dialogs.Error($"创建失败：{ex.Message}");
        }
    }

    [RelayCommand]
    private async Task DeleteBranchAsync(BranchModel? branch)
    {
        if (branch is null || !_git.IsRepositoryOpen) return;
        if (branch.IsHead)
        {
            _dialogs.Inform("不能删除当前所在分支。");
            return;
        }
        if (!_dialogs.ConfirmDanger($"确认删除分支 {branch.DisplayName}？未合并的提交将丢失。"))
            return;
        try
        {
            _git.DeleteBranch(branch.DisplayName, force: true);
            await (_parent?.RefreshAllAsync() ?? Task.CompletedTask);
        }
        catch (Exception ex)
        {
            _dialogs.Error($"删除失败：{ex.Message}");
        }
    }

    [RelayCommand]
    private async Task CreateTagAsync()
    {
        if (!_git.IsRepositoryOpen) return;
        var name = _dialogs.Prompt("请输入新标签名：");
        if (string.IsNullOrWhiteSpace(name)) return;
        var msg = _dialogs.Prompt("附注消息（可留空创建轻量标签）：");
        try
        {
            _git.CreateTag(name.Trim(), null, string.IsNullOrWhiteSpace(msg) ? null : msg);
            await (_parent?.RefreshAllAsync() ?? Task.CompletedTask);
        }
        catch (Exception ex)
        {
            _dialogs.Error($"创建标签失败：{ex.Message}");
        }
    }

    [RelayCommand]
    private async Task DeleteTagAsync(TagModel? tag)
    {
        if (tag is null || !_git.IsRepositoryOpen) return;
        if (!_dialogs.Confirm($"确认删除标签 {tag.Name}？")) return;
        try
        {
            _git.DeleteTag(tag.Name);
            await (_parent?.RefreshAllAsync() ?? Task.CompletedTask);
        }
        catch (Exception ex)
        {
            _dialogs.Error($"删除失败：{ex.Message}");
        }
    }

    // ── 远程仓库管理 ──

    [RelayCommand]
    private async Task AddRemoteAsync()
    {
        if (!_git.IsRepositoryOpen) return;
        var name = _dialogs.Prompt("远程名称（如 origin）：", "origin");
        if (string.IsNullOrWhiteSpace(name)) return;
        var url = _dialogs.Prompt("远程 URL（如 https://github.com/user/repo.git）：");
        if (string.IsNullOrWhiteSpace(url)) return;
        try
        {
            _git.AddRemote(name.Trim(), url.Trim());
            await (_parent?.RefreshAllAsync() ?? Task.CompletedTask);
        }
        catch (Exception ex)
        {
            _dialogs.Error($"添加远程失败：{ex.Message}");
        }
    }

    [RelayCommand]
    private async Task RemoveRemoteAsync(RemoteInfo? remote)
    {
        if (remote is null || !_git.IsRepositoryOpen) return;
        if (!_dialogs.ConfirmDanger($"确认删除远程 {remote.Name}？相关 fetch/push 配置将一并移除。")) return;
        try
        {
            _git.RemoveRemote(remote.Name);
            await (_parent?.RefreshAllAsync() ?? Task.CompletedTask);
        }
        catch (Exception ex)
        {
            _dialogs.Error($"删除远程失败：{ex.Message}");
        }
    }

    [RelayCommand]
    private async Task FetchRemoteAsync(RemoteInfo? remote)
    {
        if (remote is null || _parent is null) return;
        await _parent.FetchAsync(remote.Name);
    }

    [RelayCommand]
    private async Task PushRemoteAsync(RemoteInfo? remote)
    {
        if (remote is null || _parent is null) return;
        await _parent.PushAsync(remote.Name, branchName: null, force: false);
    }

    [RelayCommand]
    private async Task ManageRemotesAsync()
    {
        if (_parent is not null)
            await _parent.OpenRemoteManagerAsync();
    }

    private static void ReplaceAll<T>(ObservableCollection<T> target, IEnumerable<T> source)
    {
        target.Clear();
        foreach (var item in source)
            target.Add(item);
    }
}
