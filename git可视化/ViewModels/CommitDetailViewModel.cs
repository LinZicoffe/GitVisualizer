using System.Collections.ObjectModel;
using System.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using GitVisualizer.Models;
using GitVisualizer.Services;

namespace GitVisualizer.ViewModels;

public partial class CommitDetailViewModel : ObservableObject
{
    private readonly IDialogService _dialogs;
    private readonly IGitService _git;

    /// <summary>选择令牌：用户快速切换提交时，令旧的后台 diff 结果失效，避免覆盖较新的选择。</summary>
    private int _showToken;

    public CommitDetailViewModel(IDialogService dialogs, IGitService git)
    {
        _dialogs = dialogs;
        _git = git;
    }

    [ObservableProperty] private CommitModel? _commit;
    [ObservableProperty] private ObservableCollection<DiffEntryModel> _changes = new();
    [ObservableProperty] private DiffEntryModel? _selectedFile;
    [ObservableProperty] private ObservableCollection<DiffLineModel> _currentDiffLines = new();
    [ObservableProperty] private string _statsText = string.Empty;
    [ObservableProperty] private string _refsText = string.Empty;

    /// <summary>
    /// 显示提交详情：CommitModel / Refs 立即呈现，Diff 在后台线程计算（含 Patch 全量解析），
    /// 避免选中大提交时冻结 UI（违反「Git I/O 绝不在 UI 线程」约定）。
    /// </summary>
    public async Task ShowAsync(CommitModel commit)
    {
        // Interlocked 原子自增：防御未来若 ShowAsync 被非 UI 线程触发的数据竞争
        var token = Interlocked.Increment(ref _showToken);
        Commit = commit;
        RefsText = commit.Refs.Count > 0 ? string.Join(", ", commit.Refs) : string.Empty;
        StatsText = "加载中…";
        Changes.Clear();
        CurrentDiffLines.Clear();
        SelectedFile = null;

        if (!_git.IsRepositoryOpen) return;

        IReadOnlyList<DiffEntryModel> diffs;
        try
        {
            // Phase 1：后台线程跑 Diff（含 Patch 全量解析），避免冻结 UI
            diffs = await Task.Run(() => _git.DiffCommitVsParent(commit.Sha));
        }
        catch (Exception ex)
        {
            if (token != _showToken) return; // 已被新选择取代，静默丢弃
            StatsText = string.Empty;
            _dialogs.Error($"加载提交详情失败：{ex.Message}");
            return;
        }

        // Phase 2：回到 UI 线程赋值；若期间用户已切换提交则丢弃本次结果
        if (token != _showToken) return;

        Changes = new ObservableCollection<DiffEntryModel>(diffs);
        int added = diffs.Sum(d => d.LinesAdded);
        int deleted = diffs.Sum(d => d.LinesDeleted);
        StatsText = $"{diffs.Count} 文件 · +{added} / -{deleted}";

        if (Changes.Count > 0)
            SelectFile(Changes[0]);
    }

    public void SelectFile(DiffEntryModel entry)
    {
        SelectedFile = entry;
        CurrentDiffLines = new ObservableCollection<DiffLineModel>(entry.Lines);
    }

    public void Clear()
    {
        Interlocked.Increment(ref _showToken); // 使任何在途的异步加载失效
        Commit = null;
        Changes.Clear();
        SelectedFile = null;
        CurrentDiffLines.Clear();
        StatsText = string.Empty;
        RefsText = string.Empty;
    }
}
