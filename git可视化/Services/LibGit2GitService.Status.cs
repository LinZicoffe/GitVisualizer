using GitVisualizer.Models;
using LibGit2Sharp;

namespace GitVisualizer.Services;

public sealed partial class LibGit2GitService
{
    public IReadOnlyList<FileChangeModel> GetStatus()
    {
        var repo = Repo;
        var result = new List<FileChangeModel>(32);

        var status = repo.RetrieveStatus(new StatusOptions
        {
            IncludeUntracked = true,
            RecurseUntrackedDirs = true,
            Show = StatusShowOption.IndexAndWorkDir
        });

        foreach (var entry in status)
        {
            var (group, code) = Classify(entry.State);
            result.Add(new FileChangeModel
            {
                Path = entry.FilePath,
                OldPath = ResolveOldPath(entry),
                Group = group,
                StatusCode = code
            });
        }

        return result;
    }

    public void Stage(IEnumerable<string> paths) => LibGit2Sharp.Commands.Stage(Repo, paths.ToList());
    public void StageAll() => LibGit2Sharp.Commands.Stage(Repo, "*");
    public void Unstage(IEnumerable<string> paths) => LibGit2Sharp.Commands.Unstage(Repo, paths.ToList());
    public void UnstageAll() => LibGit2Sharp.Commands.Unstage(Repo, "*");

    public void DiscardWorkspaceChanges(IEnumerable<string> paths)
    {
        var repo = Repo;
        var opts = new CheckoutOptions { CheckoutModifiers = CheckoutModifiers.Force };
        var failed = new List<string>();
        foreach (var p in paths)
        {
            try { LibGit2Sharp.Commands.Checkout(repo, p, opts); }
            catch (Exception ex) { failed.Add($"{p}: {ex.Message}"); }
        }
        if (failed.Count > 0)
            throw new GitServiceException($"部分文件丢弃失败：\n{string.Join("\n", failed)}");
    }

    public void RemoveUntrackedFiles() => Repo.RemoveUntrackedFiles();

    public string Commit(string message, string? authorName = null, string? authorEmail = null, bool amend = false, bool allowEmpty = false)
    {
        if (string.IsNullOrWhiteSpace(message))
            throw new GitServiceException("提交信息不能为空。");

        var repo = Repo;
        var sig = GetSignature(authorName, authorEmail);
        var opts = new CommitOptions { AmendPreviousCommit = amend, AllowEmptyCommit = allowEmpty };

        try { return repo.Commit(message, sig, sig, opts).Sha; }
        catch (EmptyCommitException ex) when (!allowEmpty)
        {
            throw new GitServiceException("没有任何改动可以提交（如需空提交请勾选允许空提交）。", ex);
        }
        catch (Exception ex) when (ex is not GitServiceException)
        {
            throw new GitServiceException($"提交失败：{ex.Message}", ex);
        }
    }

    private static string? ResolveOldPath(StatusEntry entry)
    {
        var idx = entry.IndexToWorkDirRenameDetails;
        if (idx is not null) return idx.OldFilePath;
        var head = entry.HeadToIndexRenameDetails;
        return head?.OldFilePath;
    }

    private static (FileChangeGroup group, string code) Classify(FileStatus state)
    {
        if (state.HasFlag(FileStatus.NewInIndex)) return (FileChangeGroup.StagedAdded, "A");
        if (state.HasFlag(FileStatus.ModifiedInIndex)) return (FileChangeGroup.StagedModified, "M");
        if (state.HasFlag(FileStatus.DeletedFromIndex)) return (FileChangeGroup.StagedDeleted, "D");
        if (state.HasFlag(FileStatus.RenamedInIndex)) return (FileChangeGroup.StagedRenamed, "R");

        if (state.HasFlag(FileStatus.NewInWorkdir)) return (FileChangeGroup.Untracked, "?");
        if (state.HasFlag(FileStatus.ModifiedInWorkdir)) return (FileChangeGroup.Modified, "M");
        if (state.HasFlag(FileStatus.DeletedFromWorkdir)) return (FileChangeGroup.Missing, "D");
        if (state.HasFlag(FileStatus.RenamedInWorkdir)) return (FileChangeGroup.RenamedInWorkDir, "R");

        if (state.HasFlag(FileStatus.Conflicted)) return (FileChangeGroup.Conflicted, "U");
        if (state.HasFlag(FileStatus.Ignored)) return (FileChangeGroup.Ignored, "!");
        return (FileChangeGroup.Modified, "?");
    }
}
