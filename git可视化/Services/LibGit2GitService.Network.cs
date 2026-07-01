using GitVisualizer.Helpers;
using LibGit2Sharp;

namespace GitVisualizer.Services;

public sealed partial class LibGit2GitService
{
    // ── 远程管理 ──

    public void AddRemote(string name, string url)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new GitServiceException("远程名称不能为空。");
        ValidateRemoteName(name);
        // P0-B：URL 安全校验（HTTPS-only + 无内嵌凭据）
        ValidateRemoteUrl(url);

        lock (_repoLock)
        {
            var repo = Repo;
            if (repo.Network.Remotes[name] is not null)
                throw new GitServiceException($"远程已存在：{name}");

            try { repo.Network.Remotes.Add(name, url.Trim()); }
            catch (Exception ex) when (ex is not GitServiceException)
            {
                // 脱敏：错误消息可能含内嵌凭据的 URL
                throw new GitServiceException($"添加远程失败：{UrlHelper.RedactUrl(ex.Message)}", ex);
            }
        }
    }

    public void RemoveRemote(string name)
    {
        lock (_repoLock)
        {
            var repo = Repo;
            if (repo.Network.Remotes[name] is null)
                throw new GitServiceException($"远程不存在：{name}");

            repo.Network.Remotes.Remove(name);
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

    public void RenameRemote(string oldName, string newName)
    {
        if (string.IsNullOrWhiteSpace(newName))
            throw new GitServiceException("新远程名称不能为空。");
        ValidateRemoteName(newName);

        lock (_repoLock)
        {
            var repo = Repo;
            var existing = repo.Network.Remotes[oldName]
                ?? throw new GitServiceException($"远程不存在：{oldName}");
            if (repo.Network.Remotes[newName] is not null)
                throw new GitServiceException($"远程名已存在：{newName}");

            // LibGit2Sharp 无直接 Rename，用删后重建。原实现仅保留 url，会丢失 PushUrl 与自定义 refspec；
            // 这里完整备份并在重建后恢复，避免静默数据丢失。
            var url = existing.Url;
            var pushUrl = existing.PushUrl;
            var fetchSpecs = existing.FetchRefSpecs.Select(s => s.Specification).ToList();
            var pushSpecs = existing.PushRefSpecs.Select(s => s.Specification).ToList();

            // P2 纵深防御：重建前的 Add 会绕过写入校验路径。若 .git/config 含历史遗留的
            // 不安全 URL（手工写入或子模块带入），此处重新校验避免原样传播。
            // url 必非空（remote 存在即有 url）；pushUrl 仅在非空时校验。
            ValidateRemoteUrl(url);
            if (!string.IsNullOrEmpty(pushUrl)) ValidateRemoteUrl(pushUrl);

            repo.Network.Remotes.Remove(oldName);
            var added = repo.Network.Remotes.Add(newName, url);

            // 恢复自定义 PushUrl（Add 默认把 pushUrl 设为 url）
            if (!string.IsNullOrEmpty(pushUrl) && pushUrl != url)
                repo.Network.Remotes.Update(added.Name, r => r.PushUrl = pushUrl);

            // Add 自动生成默认 fetch refspec（+refs/heads/*:refs/remotes/<newName>/*），
            // 仅追加「非默认且未随重命名自动更新」的额外 refspec，避免重复。
            var defaultFetchNew = $"+refs/heads/*:refs/remotes/{newName}/*";
            var defaultFetchOld = $"+refs/heads/*:refs/remotes/{oldName}/*";
            var extraFetch = fetchSpecs
                .Where(s => s != defaultFetchNew && s != defaultFetchOld)
                .ToList();
            if (extraFetch.Count > 0)
            {
                repo.Network.Remotes.Update(added.Name, r =>
                {
                    foreach (var s in extraFetch) r.FetchRefSpecs.Add(s);
                });
            }
            if (pushSpecs.Count > 0)
            {
                repo.Network.Remotes.Update(added.Name, r =>
                {
                    foreach (var s in pushSpecs) r.PushRefSpecs.Add(s);
                });
            }
        }
    }

    public void SetRemoteUrl(string name, string url, bool isPushUrl = false)
    {
        // P0-B：URL 安全校验
        ValidateRemoteUrl(url);

        lock (_repoLock)
        {
            var repo = Repo;
            if (repo.Network.Remotes[name] is null)
                throw new GitServiceException($"远程不存在：{name}");

            var trimmed = url.Trim();
            if (isPushUrl)
                repo.Network.Remotes.Update(name, r => r.PushUrl = trimmed);
            else
                repo.Network.Remotes.Update(name, r => r.Url = trimmed);
        }
    }

    // ── 网络传输 ──

    public void Fetch(string remoteName, bool prune = false, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        // P0-3：操作开始前响应取消（保守策略：libgit2 中途取消无 .git 完整性保证，故仅入口检查）
        cancellationToken.ThrowIfCancellationRequested();
        lock (_repoLock)
        {
            var repo = Repo;
            var remote = repo.Network.Remotes[remoteName]
                ?? throw new GitServiceException($"远程不存在：{remoteName}");

            var opts = new FetchOptions
            {
                Prune = prune,
                CredentialsProvider = BuildCredentialsHandler(remote.Url),
                OnTransferProgress = p =>
                {
                    progress?.Report($"接收对象：{p.ReceivedObjects}/{p.TotalObjects}");
                    return true;
                },
                OnProgress = serverProgress =>
                {
                    progress?.Report(serverProgress);
                    return true;
                }
            };

            try
            {
                progress?.Report($"正在抓取 {remoteName}…");
                LibGit2Sharp.Commands.Fetch(repo, remoteName, remote.FetchRefSpecs.Select(s => s.Specification), opts, null);
                progress?.Report($"抓取完成。");
            }
            catch (Exception ex) when (ex is not GitServiceException)
            {
                // 脱敏：.git/config 残留的含 token URL 会随 LibGit2Sharp 错误消息弹窗
                throw new GitServiceException($"抓取失败：{UrlHelper.RedactUrl(ex.Message)}", ex);
            }
        }
    }

    public void Pull(IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        // P0-3：操作开始前响应取消（保守策略，理由同 Fetch）
        cancellationToken.ThrowIfCancellationRequested();
        lock (_repoLock)
        {
            var repo = Repo;
            var trackedBranch = repo.Head.TrackedBranch
                ?? throw new GitServiceException("当前分支未设置上游，无法 pull。请先设置上游或 push。");

            var remote = trackedBranch.RemoteName is { } rn && repo.Network.Remotes[rn] is { } r
                ? r
                : throw new GitServiceException($"找不到上游远程：{trackedBranch.RemoteName}");

            var sig = GetSignature(null, null);
            var fetchOpts = new FetchOptions
            {
                CredentialsProvider = BuildCredentialsHandler(remote.Url),
                OnTransferProgress = p =>
                {
                    progress?.Report($"接收对象：{p.ReceivedObjects}/{p.TotalObjects}");
                    return true;
                },
                OnProgress = msg => { progress?.Report(msg); return true; }
            };

            var pullOpts = new PullOptions
            {
                FetchOptions = fetchOpts,
                MergeOptions = new MergeOptions
                {
                    FastForwardStrategy = FastForwardStrategy.Default
                }
            };

            try
            {
                progress?.Report("正在 pull（merge）…");
                var result = LibGit2Sharp.Commands.Pull(repo, sig, pullOpts);
                progress?.Report($"Pull 完成：{result.Status}");
            }
            catch (Exception ex) when (ex is not GitServiceException)
            {
                // 脱敏：错误消息可能含远程 URL 与内嵌凭据
                throw new GitServiceException($"Pull 失败：{UrlHelper.RedactUrl(ex.Message)}", ex);
            }
        }
    }

    public void Push(string remoteName, string? branchName = null, bool force = false, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        // P0-3：操作开始前响应取消（保守策略，理由同 Fetch）
        cancellationToken.ThrowIfCancellationRequested();
        lock (_repoLock)
        {
            var repo = Repo;
            var remote = repo.Network.Remotes[remoteName]
                ?? throw new GitServiceException($"远程不存在：{remoteName}");

            var branch = string.IsNullOrEmpty(branchName)
                ? repo.Head
                : repo.Branches[branchName]
                    ?? throw new GitServiceException($"分支不存在：{branchName}");

            if (branch.Tip is null)
                throw new GitServiceException("分支没有任何提交，无法 push。");

            // object specifier：refs/heads/<branch>
            var isHead = ReferenceEquals(branch, repo.Head);
            var branchRef = isHead ? repo.Head.FriendlyName : branch.FriendlyName;
            // P0：前导 '+' 表示允许非快进（force push 会覆盖远程提交）。历史 bug 是无条件 '+',
            // 导致所有普通 push 都静默强推、覆盖远程他人提交。此处严格按 force 开关决定，杜绝数据丢失。
            var forcePrefix = force ? "+" : string.Empty;
            var objectSpecifier = $"{forcePrefix}refs/heads/{branchRef}:refs/heads/{branchRef}";

            // LibGit2Sharp 在部分引用推送失败（非快进、权限不足等）时不抛异常，
            // 仅回调 OnPushStatusError。记录错误并在结束后转为异常，避免上层误判推送成功。
            bool hadError = false;
            var pushOpts = new PushOptions
            {
                CredentialsProvider = BuildCredentialsHandler(remote.Url),
                OnPushStatusError = err =>
                {
                    hadError = true;
                    progress?.Report($"推送失败（{err.Reference}）：{err.Message}");
                },
                OnPushTransferProgress = (target, sent, total) =>
                {
                    progress?.Report($"推送对象：{sent}/{total}");
                    return true;
                }
            };

            try
            {
                progress?.Report($"正在推送 {branchRef} → {remoteName}…");
                repo.Network.Push(remote, objectSpecifier, pushOpts);
                progress?.Report($"推送完成。");
                if (hadError)
                    throw new GitServiceException("部分引用推送失败，详见进度信息。");
            }
            catch (Exception ex) when (ex is not GitServiceException)
            {
                // 脱敏：错误消息可能含远程 URL 与内嵌凭据
                throw new GitServiceException($"推送失败：{UrlHelper.RedactUrl(ex.Message)}", ex);
            }
        }
    }

    /// <summary>
    /// 从 <see cref="_credentials"/> 按 host 取凭据，构造 LibGit2Sharp CredentialsHandler。
    /// 后台线程调用；凭据必须已由 ViewModel 在 UI 线程预存入。
    /// </summary>
    private LibGit2Sharp.Handlers.CredentialsHandler BuildCredentialsHandler(string url)
    {
        var host = UrlHelper.ExtractHost(url);
        return (_url, userFromUrl, types) =>
        {
            var cred = _credentials.Get(host);
            if (cred is null)
                throw new GitServiceException(
                    $"未找到 {host} 的凭据。请在推送/抓取前通过对话框输入 Personal Access Token。");
            return new UsernamePasswordCredentials
            {
                Username = cred.Username,
                Password = cred.Token
            };
        };
    }

    /// <summary>
    /// 校验远程名称只含安全字符（字母/数字/点/下划线/连字符/斜杠），
    /// 拒绝以连字符开头或包含空格/特殊字符的名称，防止污染 .git/config。
    /// </summary>
    private static void ValidateRemoteName(string name)
    {
        // P2-05：仅允许 [a-zA-Z0-9._/-]，首字符必须为字母或数字
        if (!System.Text.RegularExpressions.Regex.IsMatch(name, @"^[a-zA-Z0-9][a-zA-Z0-9._\-/]*$"))
            throw new GitServiceException(
                $"远程名称 \"{name}\" 包含非法字符。仅允许字母、数字、点、下划线、连字符、斜杠，且不能以连字符开头。");
    }
}
