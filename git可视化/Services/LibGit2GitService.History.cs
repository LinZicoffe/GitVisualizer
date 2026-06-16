using GitVisualizer.Models;
using LibGit2Sharp;

namespace GitVisualizer.Services;

public sealed partial class LibGit2GitService
{
    public IReadOnlyList<BranchModel> GetBranches()
    {
        lock (_repoLock)
        {
            var repo = Repo;
            var list = new List<BranchModel>(repo.Branches.Count());

            foreach (var b in repo.Branches)
            {
                var tip = b.Tip;
                list.Add(new BranchModel
                {
                    Name = b.CanonicalName,
                    DisplayName = b.FriendlyName,
                    IsHead = b.IsCurrentRepositoryHead,
                    IsRemote = b.IsRemote,
                    Upstream = b.TrackedBranch?.FriendlyName,
                    TipSha = tip?.Sha ?? string.Empty,
                    TipMessage = tip?.MessageShort ?? "(无提交)",
                    TipDate = tip?.Author.When ?? DateTimeOffset.MinValue,
                    AheadBy = b.TrackingDetails.AheadBy ?? 0,
                    BehindBy = b.TrackingDetails.BehindBy ?? 0
                });
            }

            return list;
        }
    }

    public void Checkout(string branchName)
    {
        lock (_repoLock)
        {
            var repo = Repo;
            var branch = repo.Branches[branchName]
                ?? throw new GitServiceException($"分支不存在：{branchName}");
            LibGit2Sharp.Commands.Checkout(repo, branch);
        }
    }

    public void CreateBranch(string name, string? startPointSha = null)
    {
        lock (_repoLock)
        {
            var repo = Repo;
            if (repo.Branches[name] is not null)
                throw new GitServiceException($"分支已存在：{name}");

            if (startPointSha is null)
            {
                if (repo.Head.Tip is null) throw new GitEmptyRepositoryException();
                repo.Branches.Add(name, repo.Head.Tip);
            }
            else
            {
                var commit = repo.Lookup<Commit>(startPointSha)
                    ?? throw new GitServiceException($"找不到提交：{startPointSha}");
                repo.Branches.Add(name, commit);
            }
        }
    }

    public void DeleteBranch(string name, bool force = false)
    {
        lock (_repoLock)
        {
            var repo = Repo;
            var branch = repo.Branches[name]
                ?? throw new GitServiceException($"分支不存在：{name}");

            if (branch.IsCurrentRepositoryHead && !force)
                throw new GitServiceException("不能删除当前所在分支。请先切换到其他分支。");

            repo.Branches.Remove(name);
        }
    }

    public void RenameBranch(string oldName, string newName)
    {
        lock (_repoLock)
        {
            var repo = Repo;
            if (repo.Branches[newName] is not null)
                throw new GitServiceException($"分支名已存在：{newName}");
            if (repo.Branches[oldName] is null)
                throw new GitServiceException($"分支不存在：{oldName}");

            repo.Branches.Rename(oldName, newName);
        }
    }

    public void SetCurrentBranchUpstream(string remoteName, string remoteBranchName)
    {
        lock (_repoLock)
        {
            var repo = Repo;
            var remote = repo.Network.Remotes[remoteName]
                ?? throw new GitServiceException($"远程不存在：{remoteName}");

            var canonical = $"refs/heads/{repo.Head.FriendlyName}";
            var branch = repo.Branches[canonical]
                ?? throw new GitServiceException("当前 HEAD 不可识别为本地分支。");

            var tracked = repo.Branches[$"{remoteName}/{remoteBranchName}"];
            if (tracked is null)
            {
                var refSpec = $"+refs/heads/{remoteBranchName}:refs/remotes/{remoteName}/{remoteBranchName}";
                repo.Network.Remotes.Update(remoteName, r => r.FetchRefSpecs.Add(refSpec));
                LibGit2Sharp.Commands.Fetch(repo, remoteName, new[] { remoteBranchName }, new FetchOptions(), null);
                tracked = repo.Branches[$"{remoteName}/{remoteBranchName}"];
            }
            if (tracked is null) return;

            repo.Branches.Update(branch, b => b.TrackedBranch = tracked.CanonicalName);
        }
    }

    public IReadOnlyList<CommitModel> GetHistory(int? maxCount = 1000)
    {
        lock (_repoLock)
        {
            var repo = Repo;
            var list = new List<CommitModel>(maxCount ?? 500);

            // 拓扑优先排序：rebase / cherry-pick 后 AuthorDate ≠ CommitDate，
            // 纯时间排序会打乱父子关系，导致 Lane 连线错乱。
            var commits = repo.Commits.QueryBy(new CommitFilter
            {
                SortBy = CommitSortStrategies.Topological | CommitSortStrategies.Time
            });

            var count = 0;
            foreach (var c in commits)
            {
                var msg = c.Message ?? string.Empty;
                var nl = msg.IndexOf('\n');
                list.Add(new CommitModel
                {
                    Sha = c.Sha,
                    ShaShort = c.Sha.Length >= 7 ? c.Sha[..7] : c.Sha,
                    Message = msg,
                    Title = nl < 0 ? msg : msg[..nl].TrimEnd(),
                    Body = nl < 0 ? string.Empty : msg[(nl + 1)..].TrimStart(),
                    AuthorName = c.Author.Name ?? string.Empty,
                    AuthorEmail = c.Author.Email ?? string.Empty,
                    AuthorDate = c.Author.When,
                    CommitterName = c.Committer.Name ?? string.Empty,
                    CommitterEmail = c.Committer.Email ?? string.Empty,
                    CommitDate = c.Committer.When,
                    Parents = c.Parents.Select(p => p.Sha).ToList()
                });
                count++;
                if (maxCount is { } limit && limit > 0 && count >= limit) break;
            }
            return list;
        }
    }

    public IReadOnlyDictionary<string, IReadOnlyList<string>> GetRefDecorations()
    {
        lock (_repoLock)
        {
            var repo = Repo;
            var map = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

            foreach (var b in repo.Branches.Where(b => b.Tip is not null))
            {
                var label = b.IsCurrentRepositoryHead
                    ? $"HEAD → {b.FriendlyName}"
                    : b.FriendlyName;
                AddRef(map, b.Tip!.Sha, label);
            }
            foreach (var t in repo.Tags)
            {
                if (t.Target is Commit target)
                    AddRef(map, target.Sha, t.FriendlyName);
            }
            if (repo.Info.IsHeadDetached && repo.Head.Tip is { } head)
                AddRef(map, head.Sha, "HEAD (detached)");

            return map.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<string>)kv.Value);
        }
    }

    private static void AddRef(Dictionary<string, List<string>> map, string sha, string label)
    {
        if (!map.TryGetValue(sha, out var list))
        {
            list = new List<string>(2);
            map[sha] = list;
        }
        list.Add(label);
    }
}
