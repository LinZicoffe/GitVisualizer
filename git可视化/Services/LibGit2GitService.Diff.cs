using System.Text.RegularExpressions;
using GitVisualizer.Models;
using LibGit2Sharp;

namespace GitVisualizer.Services;

public sealed partial class LibGit2GitService
{
    public IReadOnlyList<DiffEntryModel> DiffWorkdirVsIndex()
    {
        lock (_repoLock)
        {
            var repo = Repo;
            var changes = repo.Diff.Compare<TreeChanges>();
            var patch = repo.Diff.Compare<Patch>();
            return BuildDiffEntries(changes, patch);
        }
    }

    public IReadOnlyList<DiffEntryModel> DiffIndexVsHead()
    {
        lock (_repoLock)
        {
            var repo = Repo;
            var headTree = repo.Head.Tip?.Tree;
            if (headTree is null) return DiffWorkdirVsIndex();
            var changes = repo.Diff.Compare<TreeChanges>(headTree, DiffTargets.Index);
            var patch = repo.Diff.Compare<Patch>(headTree, DiffTargets.Index);
            return BuildDiffEntries(changes, patch);
        }
    }

    public IReadOnlyList<DiffEntryModel> DiffWorkdirVsHead()
    {
        lock (_repoLock)
        {
            var repo = Repo;
            var headTree = repo.Head.Tip?.Tree;
            if (headTree is null) return DiffWorkdirVsIndex();
            var changes = repo.Diff.Compare<TreeChanges>(headTree, DiffTargets.WorkingDirectory);
            var patch = repo.Diff.Compare<Patch>(headTree, DiffTargets.WorkingDirectory);
            return BuildDiffEntries(changes, patch);
        }
    }

    public IReadOnlyList<DiffEntryModel> DiffCommits(string oldSha, string newSha)
    {
        lock (_repoLock)
        {
            var repo = Repo;
            var oldCommit = repo.Lookup<Commit>(oldSha) ?? throw new GitServiceException($"找不到提交 {oldSha}");
            var newCommit = repo.Lookup<Commit>(newSha) ?? throw new GitServiceException($"找不到提交 {newSha}");

            var changes = repo.Diff.Compare<TreeChanges>(oldCommit.Tree, newCommit.Tree);
            var patch = repo.Diff.Compare<Patch>(oldCommit.Tree, newCommit.Tree);
            return BuildDiffEntries(changes, patch);
        }
    }

    public IReadOnlyList<DiffEntryModel> DiffCommitVsParent(string sha)
    {
        lock (_repoLock)
        {
            var repo = Repo;
            var commit = repo.Lookup<Commit>(sha) ?? throw new GitServiceException($"找不到提交 {sha}");

            var parents = commit.Parents.ToList();
            if (parents.Count == 0)
            {
                var changes = repo.Diff.Compare<TreeChanges>(null, commit.Tree);
                var patch = repo.Diff.Compare<Patch>(null, commit.Tree);
                return BuildDiffEntries(changes, patch);
            }

            return DiffCommits(parents[0].Sha, sha);
        }
    }

    public IReadOnlyList<RemoteInfo> GetRemotes()
    {
        lock (_repoLock)
        {
            var repo = Repo;
            return repo.Network.Remotes
                .Select(r => new RemoteInfo
                {
                    Name = r.Name,
                    Url = r.Url ?? string.Empty,
                    PushUrl = r.PushUrl ?? r.Url ?? string.Empty,
                    FetchRefSpecs = r.FetchRefSpecs.Select(s => s.Specification).ToList(),
                    PushRefSpecs = r.PushRefSpecs.Select(s => s.Specification).ToList()
                })
                .ToList();
        }
    }

    private static List<DiffEntryModel> BuildDiffEntries(TreeChanges changes, Patch patch)
    {
        // 保存 PatchEntryChanges 而非纯字符串，以便直接取 LinesAdded/LinesDeleted
        var patchByPath = new Dictionary<string, PatchEntryChanges>(StringComparer.Ordinal);
        foreach (var p in patch)
        {
            if (!patchByPath.ContainsKey(p.Path))
                patchByPath[p.Path] = p;
        }

        var result = new List<DiffEntryModel>(changes.Count());
        foreach (var change in changes)
        {
            var hasPatch = patchByPath.TryGetValue(change.Path, out var entry);
            var patchText = hasPatch ? ExtractPatchText(entry!) : string.Empty;
            var kind = MapChangeKind(change.Status);
            var isBinary = patchText.Contains("Binary files", StringComparison.OrdinalIgnoreCase)
                        || patchText.Contains("GIT binary patch", StringComparison.OrdinalIgnoreCase);

            // 优先使用 LibGit2Sharp 内置统计，避免自行字符串解析把 ---/+++ 头部误算
            int added = entry?.LinesAdded ?? 0;
            int deleted = entry?.LinesDeleted ?? 0;
            if (!hasPatch || (added == 0 && deleted == 0 && patchText.Length > 0))
                (added, deleted) = CountLines(patchText);

            result.Add(new DiffEntryModel
            {
                Path = change.Path,
                OldPath = change.OldPath,
                Kind = kind,
                LinesAdded = added,
                LinesDeleted = deleted,
                IsBinary = isBinary,
                Patch = patchText,
                Lines = isBinary ? Array.Empty<DiffLineModel>() : ParsePatch(patchText)
            });
        }
        return result;
    }

    private static string ExtractPatchText(PatchEntryChanges entry)
    {
        try { return entry.Patch ?? string.Empty; }
        catch { return string.Empty; }
    }

    /// <summary>字符串 fallback 统计：跳过 diff 头部行（--- / +++ / diff --git 等）。</summary>
    private static (int added, int deleted) CountLines(string patch)
    {
        if (string.IsNullOrEmpty(patch)) return (0, 0);
        int added = 0, deleted = 0;
        foreach (var line in patch.Split('\n'))
        {
            if (line.Length == 0) continue;
            // 跳过 diff 头部行，避免 --- a/ 计为删除、+++ b/ 计为新增
            if (line.StartsWith("--- ") || line.StartsWith("+++ ") || line.StartsWith("diff --git")
                || line.StartsWith("index ") || line.StartsWith("new file") || line.StartsWith("deleted file")
                || line.StartsWith("old mode") || line.StartsWith("new mode") || line.StartsWith("rename ")
                || line.StartsWith("similarity index") || line.StartsWith("copy "))
                continue;
            if (line[0] == '+' && !line.StartsWith("+++ ")) added++;
            else if (line[0] == '-' && !line.StartsWith("--- ")) deleted++;
        }
        return (added, deleted);
    }

    private static Models.ChangeKind MapChangeKind(LibGit2Sharp.ChangeKind kind) => kind switch
    {
        LibGit2Sharp.ChangeKind.Added => Models.ChangeKind.Added,
        LibGit2Sharp.ChangeKind.Deleted => Models.ChangeKind.Deleted,
        LibGit2Sharp.ChangeKind.Modified => Models.ChangeKind.Modified,
        LibGit2Sharp.ChangeKind.Renamed => Models.ChangeKind.Renamed,
        LibGit2Sharp.ChangeKind.Copied => Models.ChangeKind.Copied,
        LibGit2Sharp.ChangeKind.TypeChanged => Models.ChangeKind.TypeChanged,
        LibGit2Sharp.ChangeKind.Conflicted => Models.ChangeKind.Conflicted,
        LibGit2Sharp.ChangeKind.Untracked => Models.ChangeKind.Untracked,
        LibGit2Sharp.ChangeKind.Ignored => Models.ChangeKind.Ignored,
        _ => Models.ChangeKind.Unmodified
    };

    private static IReadOnlyList<DiffLineModel> ParsePatch(string patch)
    {
        if (string.IsNullOrEmpty(patch)) return Array.Empty<DiffLineModel>();

        var lines = patch.Split('\n');
        var result = new List<DiffLineModel>(lines.Length);
        int oldLine = 0, newLine = 0;

        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i].TrimEnd('\r');
            if (line.Length == 0) continue;

            // 优先级 1：Hunk 头部 (@@ -X,Y +A,B @@)
            if (line[0] == '@' && line.StartsWith("@@ "))
            {
                ParseHunkHeader(line, out oldLine, out newLine);
                result.Add(new DiffLineModel
                {
                    Type = DiffLineType.HunkHeader,
                    Content = line,
                    OldLineNumber = oldLine,
                    NewLineNumber = newLine
                });
                continue;
            }

            // 优先级 2：文件头行 —— 必须在 +/- 判断之前，否则 --- a/ 被当作删除行、+++ b/ 被当作新增行
            if (IsFileHeaderLine(line))
            {
                result.Add(new DiffLineModel { Type = DiffLineType.FileHeader, Content = line });
                continue;
            }

            // 优先级 3：增删 / 上下文
            switch (line[0])
            {
                case '+':
                    result.Add(new DiffLineModel
                    {
                        Type = DiffLineType.Added,
                        Content = line[1..],
                        NewLineNumber = newLine++
                    });
                    break;
                case '-':
                    result.Add(new DiffLineModel
                    {
                        Type = DiffLineType.Deleted,
                        Content = line[1..],
                        OldLineNumber = oldLine++
                    });
                    break;
                case '\\':
                    // "\ No newline at end of file" 等
                    result.Add(new DiffLineModel { Type = DiffLineType.Context, Content = line });
                    break;
                default:
                    result.Add(new DiffLineModel
                    {
                        Type = DiffLineType.Context,
                        Content = line,
                        OldLineNumber = oldLine++,
                        NewLineNumber = newLine++
                    });
                    break;
            }
        }
        return result;
    }

    /// <summary>判断一行是否为 diff 文件头行（diff --git, ---, +++, index, 模式变更, 重命名等）。</summary>
    private static bool IsFileHeaderLine(string line)
    {
        return line.Length switch
        {
            >= 4 when line.StartsWith("diff --git") => true,
            >= 4 when line.StartsWith("--- ") => true,
            >= 4 when line.StartsWith("+++ ") => true,
            >= 6 when line.StartsWith("index ") => true,
            >= 8 when line.StartsWith("new file") => true,
            >= 12 when line.StartsWith("deleted file") => true,
            >= 8 when line.StartsWith("old mode") => true,
            >= 8 when line.StartsWith("new mode") => true,
            >= 7 when line.StartsWith("rename ") => true,
            >= 16 when line.StartsWith("similarity index") => true,
            >= 5 when line.StartsWith("copy ") => true,
            >= 9 when line.StartsWith("Binary files") => true,
            _ => false
        };
    }

    [GeneratedRegex(@"@@\s+-(\d+)(?:,\d+)?\s+\+(\d+)(?:,\d+)?\s+@@", RegexOptions.Compiled)]
    private static partial Regex HunkHeaderRegex();

    private static void ParseHunkHeader(string line, out int oldLine, out int newLine)
    {
        var m = HunkHeaderRegex().Match(line);
        if (m.Success)
        {
            oldLine = int.Parse(m.Groups[1].Value);
            newLine = int.Parse(m.Groups[2].Value);
        }
        else
        {
            oldLine = 1;
            newLine = 1;
        }
    }
}
