using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using GitVisualizer.Models;
using GitVisualizer.Services;

namespace GitVisualizer.ViewModels;

public partial class CommitDetailViewModel : ObservableObject
{
    private readonly IDialogService _dialogs;
    private readonly IGitService _git;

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

    public void Show(CommitModel commit)
    {
        Commit = commit;
        if (!_git.IsRepositoryOpen) return;

        try
        {
            var diffs = _git.DiffCommitVsParent(commit.Sha);
            Changes = new ObservableCollection<DiffEntryModel>(diffs);
            int added = diffs.Sum(d => d.LinesAdded);
            int deleted = diffs.Sum(d => d.LinesDeleted);
            StatsText = $"{diffs.Count} 文件 · +{added} / -{deleted}";
            RefsText = commit.Refs.Count > 0 ? string.Join(", ", commit.Refs) : string.Empty;

            if (Changes.Count > 0)
                SelectFile(Changes[0]);
            else
                CurrentDiffLines.Clear();
        }
        catch (Exception ex)
        {
            _dialogs.Error($"加载提交详情失败：{ex.Message}");
        }
    }

    public void SelectFile(DiffEntryModel entry)
    {
        SelectedFile = entry;
        CurrentDiffLines = new ObservableCollection<DiffLineModel>(entry.Lines);
    }

    public void Clear()
    {
        Commit = null;
        Changes.Clear();
        SelectedFile = null;
        CurrentDiffLines.Clear();
        StatsText = string.Empty;
        RefsText = string.Empty;
    }
}
