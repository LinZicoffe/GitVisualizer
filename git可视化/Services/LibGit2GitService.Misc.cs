using GitVisualizer.Models;
using LibGit2Sharp;

namespace GitVisualizer.Services;

public sealed partial class LibGit2GitService
{
    public IReadOnlyList<TagModel> GetTags()
    {
        lock (_repoLock)
        {
            var repo = Repo;
            var list = new List<TagModel>(repo.Tags.Count());
            foreach (var t in repo.Tags)
            {
                var annotated = t.Annotation;
                var target = t.Target as Commit;
                list.Add(new TagModel
                {
                    Name = t.FriendlyName,
                    IsAnnotated = annotated is not null,
                    TargetSha = target?.Sha ?? t.Target.Sha,
                    Message = annotated?.Message ?? string.Empty,
                    TaggerName = annotated?.Tagger?.Name,
                    Date = annotated?.Tagger?.When
                });
            }
            return list;
        }
    }

    public void CreateTag(string name, string? targetSha, string? message)
    {
        lock (_repoLock)
        {
            var repo = Repo;
            if (repo.Tags[name] is not null)
                throw new GitServiceException($"标签已存在：{name}");

            var target = targetSha is null ? repo.Head.Tip?.Sha : targetSha;
            if (string.IsNullOrEmpty(target)) throw new GitEmptyRepositoryException();

            if (!string.IsNullOrWhiteSpace(message))
            {
                var sig = GetSignature(null, null);
                repo.Tags.Add(name, target, sig, message);
            }
            else
            {
                repo.Tags.Add(name, target);
            }
        }
    }

    public void DeleteTag(string name)
    {
        lock (_repoLock)
        {
            var repo = Repo;
            if (repo.Tags[name] is null)
                throw new GitServiceException($"标签不存在：{name}");
            repo.Tags.Remove(name);
        }
    }

    public IReadOnlyList<StashModel> GetStashes()
    {
        lock (_repoLock)
        {
            var repo = Repo;
            var list = new List<StashModel>(repo.Stashes.Count());
            int idx = 0;
            foreach (var s in repo.Stashes)
            {
                var title = s.Message ?? string.Empty;
                var nl = title.IndexOf('\n');
                if (nl > 0) title = title[..nl];

                // libgit2 stash message 格式： "WIP on <branch>: <sha> <message>" 或自定义
                // 尝试从消息中解析分支名
                string? branchName = null;
                var msg = s.Message ?? string.Empty;
                const string wipPrefix = "WIP on ";
                var wipIdx = msg.IndexOf(wipPrefix, StringComparison.Ordinal);
                if (wipIdx >= 0)
                {
                    var start = wipIdx + wipPrefix.Length;
                    var end = msg.IndexOf(':', start);
                    if (end < 0) end = msg.IndexOf('\n', start);
                    if (end < 0) end = msg.Length;
                    branchName = msg[start..end].Trim();
                }

                list.Add(new StashModel
                {
                    Index = idx++,
                    Sha = s.WorkTree?.Sha ?? string.Empty,
                    Title = title,
                    Date = s.WorkTree?.Committer.When ?? DateTimeOffset.MinValue,
                    BranchName = branchName
                });
            }
            return list;
        }
    }

    public void Reset(ResetMode mode, string toSha)
    {
        lock (_repoLock)
        {
            var repo = Repo;
            var commit = repo.Lookup<Commit>(toSha) ?? throw new GitServiceException($"找不到提交：{toSha}");

            var libgitMode = mode switch
            {
                ResetMode.Soft => LibGit2Sharp.ResetMode.Soft,
                ResetMode.Mixed => LibGit2Sharp.ResetMode.Mixed,
                ResetMode.Hard => LibGit2Sharp.ResetMode.Hard,
                // Keep：LibGit2Sharp 0.31.0 未提供 ResetMode.Keep，回退为 Mixed（保留未提交的本地修改）
                _ => LibGit2Sharp.ResetMode.Mixed
            };
            repo.Reset(libgitMode, commit);
        }
    }

    public void RevertCommit(string sha)
    {
        lock (_repoLock)
        {
            var repo = Repo;
            var commit = repo.Lookup<Commit>(sha) ?? throw new GitServiceException($"找不到提交：{sha}");
            var sig = GetSignature(null, null);
            var result = repo.Revert(commit, sig);
            if (result.Status == RevertStatus.Conflicts)
                throw new GitServiceException("Revert 过程中产生冲突，请手动解决后再次提交。");
        }
    }

    public IReadOnlyDictionary<string, string> GetConfig(ConfigurationLevel level)
    {
        lock (_repoLock)
        {
            var repo = Repo;
            var lev = MapLevel(level);
            var entries = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var entry in repo.Config)
            {
                if (entry.Level == lev && entry.Value is not null)
                    entries[entry.Key] = entry.Value;
            }
            return entries;
        }
    }

    public void SetConfig(ConfigurationLevel level, string key, string value)
    {
        lock (_repoLock) { Repo.Config.Set(key, value, MapLevel(level)); }
    }

    public void UnsetConfig(ConfigurationLevel level, string key)
    {
        lock (_repoLock) { Repo.Config.Unset(key, MapLevel(level)); }
    }

    public (string? name, string? email) GetUserIdentity(ConfigurationLevel level)
    {
        lock (_repoLock)
        {
            var repo = Repo;
            var lev = MapLevel(level);
            var name = repo.Config.Get<string>("user.name", lev)?.Value;
            var email = repo.Config.Get<string>("user.email", lev)?.Value;
            return (name, email);
        }
    }

    public RepositoryInfo Summarize(int? pendingChanges = null)
    {
        lock (_repoLock)
        {
            var repo = Repo;
            // 调用方（RefreshAllAsync）已通过 GetStatus 扫描过一次工作区，传入计数避免此处重复扫描；
            // 独立调用（Open/Clone/Init）不传值时自行扫描一次。
            int pending = pendingChanges ?? repo.RetrieveStatus(new StatusOptions
            {
                IncludeUntracked = true,
                RecurseUntrackedDirs = true
            }).Count();

            string? headBranch = null;
            string? headSha = null;
            string? headMsg = null;

            if (repo.Info.IsHeadDetached)
            {
                if (repo.Head.Tip is { } detached)
                {
                    headSha = detached.Sha;
                    headMsg = detached.MessageShort;
                }
            }
            else
            {
                headBranch = repo.Head.FriendlyName;
                if (repo.Head.Tip is { } tip)
                {
                    headSha = tip.Sha;
                    headMsg = tip.MessageShort;
                }
            }

            return new RepositoryInfo
            {
                Path = repo.Info.WorkingDirectory?.TrimEnd(System.IO.Path.DirectorySeparatorChar) ?? string.Empty,
                HeadBranch = headBranch,
                HeadSha = headSha,
                HeadMessage = headMsg,
                IsBare = repo.Info.IsBare,
                PendingChanges = pending,
                BranchCount = repo.Branches.Count(b => !b.IsRemote),
                TagCount = repo.Tags.Count(),
                RemoteCount = repo.Network.Remotes.Count()
            };
        }
    }

    private static LibGit2Sharp.ConfigurationLevel MapLevel(ConfigurationLevel level) => level switch
    {
        ConfigurationLevel.Local => LibGit2Sharp.ConfigurationLevel.Local,
        ConfigurationLevel.Global => LibGit2Sharp.ConfigurationLevel.Global,
        ConfigurationLevel.System => LibGit2Sharp.ConfigurationLevel.System,
        _ => LibGit2Sharp.ConfigurationLevel.Local
    };
}
