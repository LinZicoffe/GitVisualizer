using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GitVisualizer.Models;
using GitVisualizer.Services;

namespace GitVisualizer.ViewModels;

public partial class HistoryViewModel : ObservableObject
{
    private readonly IDialogService _dialogs;
    private readonly IGitService _git;
    private MainViewModel? _parent;

    public HistoryViewModel(IDialogService dialogs, IGitService git)
    {
        _dialogs = dialogs;
        _git = git;
    }

    public void SetParent(MainViewModel parent) => _parent = parent;

    [ObservableProperty] private ObservableCollection<CommitModel> _commits = new();
    [ObservableProperty] private ObservableCollection<CommitGraphNode> _graphNodes = new();
    [ObservableProperty] private CommitModel? _selectedCommit;
    [ObservableProperty] private string _filter = string.Empty;
    [ObservableProperty] private int _maxRows = 1000;

    partial void OnSelectedCommitChanged(CommitModel? value)
    {
        if (value is not null && _parent is not null)
            _parent.SelectCommit(value);
    }

    /// <summary>仅做 UI 线程赋值，由 MainViewModel.RefreshAllAsync 调用。</summary>
    public void ApplySnapshot(RefreshSnapshot snapshot)
    {
        // Commits 就地更新：保留 ListBox 滚动位置；GetHistory 每次产生新对象，
        // 故按 SHA 重新定位选中项，避免选中丢失。
        var prevSha = SelectedCommit?.Sha;
        ReplaceAll(Commits, snapshot.Commits);
        if (prevSha is not null)
            SelectedCommit = Commits.FirstOrDefault(c => c.Sha == prevSha);

        // GraphNodes 保持重新赋值：CommitGraphControl 的 Nodes 依赖属性需 OnNodesChanged 触发重建查找表。
        GraphNodes = new ObservableCollection<CommitGraphNode>(snapshot.GraphNodes);
    }

    private static void ReplaceAll<T>(ObservableCollection<T> target, IEnumerable<T> source)
    {
        target.Clear();
        foreach (var item in source) target.Add(item);
    }

    public void Clear()
    {
        Commits.Clear();
        GraphNodes.Clear();
        SelectedCommit = null;
    }

    [RelayCommand]
    private async Task ApplyFilterAsync()
    {
        if (_parent is not null)
            await _parent.RefreshAllAsync();
    }

    [RelayCommand]
    private async Task ResetSoftHereAsync()
    {
        await ResetHereAsync(ResetMode.Soft);
    }

    [RelayCommand]
    private async Task ResetMixedHereAsync()
    {
        await ResetHereAsync(ResetMode.Mixed);
    }

    [RelayCommand]
    private async Task ResetHardHereAsync()
    {
        if (SelectedCommit is null || !_git.IsRepositoryOpen) return;
        if (!_dialogs.ConfirmDanger(
                $"将硬重置到 {SelectedCommit.ShaShort}。\n\n" +
                $"所有未提交改动将永久丢失，且后续提交将脱离当前分支。\n\n确认继续？"))
            return;
        await ResetHereAsync(ResetMode.Hard);
    }

    [RelayCommand]
    private async Task RevertHereAsync()
    {
        if (SelectedCommit is null || !_git.IsRepositoryOpen) return;
        try
        {
            _git.RevertCommit(SelectedCommit.Sha);
            await (_parent?.RefreshAllAsync() ?? Task.CompletedTask);
        }
        catch (Exception ex)
        {
            _dialogs.Error($"Revert 失败：{ex.Message}");
        }
    }

    private async Task ResetHereAsync(ResetMode mode)
    {
        if (SelectedCommit is null || !_git.IsRepositoryOpen) return;
        try
        {
            _git.Reset(mode, SelectedCommit.Sha);
            await (_parent?.RefreshAllAsync() ?? Task.CompletedTask);
        }
        catch (Exception ex)
        {
            _dialogs.Error($"重置失败：{ex.Message}");
        }
    }
}
