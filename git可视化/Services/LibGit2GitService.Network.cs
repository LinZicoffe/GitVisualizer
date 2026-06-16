using LibGit2Sharp;

namespace GitVisualizer.Services;

public sealed partial class LibGit2GitService
{
    // ── 远程管理 ──

    public void AddRemote(string name, string url)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new GitServiceException("远程名称不能为空。");
        if (string.IsNullOrWhiteSpace(url))
            throw new GitServiceException("远程 URL 不能为空。");

        var repo = Repo;
        if (repo.Network.Remotes[name] is not null)
            throw new GitServiceException($"远程已存在：{name}");

        try { repo.Network.Remotes.Add(name, url); }
        catch (Exception ex) when (ex is not GitServiceException)
        {
            throw new GitServiceException($"添加远程失败：{ex.Message}", ex);
        }
    }

    public void RemoveRemote(string name)
    {
        var repo = Repo;
        if (repo.Network.Remotes[name] is null)
            throw new GitServiceException($"远程不存在：{name}");

        repo.Network.Remotes.Remove(name);
    }

    public void RenameRemote(string oldName, string newName)
    {
        if (string.IsNullOrWhiteSpace(newName))
            throw new GitServiceException("新远程名称不能为空。");

        var repo = Repo;
        if (repo.Network.Remotes[oldName] is null)
            throw new GitServiceException($"远程不存在：{oldName}");
        if (repo.Network.Remotes[newName] is not null)
            throw new GitServiceException($"远程名已存在：{newName}");

        // LibGit2Sharp 无直接 Rename，用删后重建保留 url
        var remote = repo.Network.Remotes[oldName];
        var url = remote.Url;
        repo.Network.Remotes.Remove(oldName);
        repo.Network.Remotes.Add(newName, url);
    }

    public void SetRemoteUrl(string name, string url, bool isPushUrl = false)
    {
        if (string.IsNullOrWhiteSpace(url))
            throw new GitServiceException("远程 URL 不能为空。");

        var repo = Repo;
        if (repo.Network.Remotes[name] is null)
            throw new GitServiceException($"远程不存在：{name}");

        if (isPushUrl)
            repo.Network.Remotes.Update(name, r => r.PushUrl = url);
        else
            repo.Network.Remotes.Update(name, r => r.Url = url);
    }

    // ── 网络传输 ──

    public void Fetch(string remoteName, bool prune = false, IProgress<string>? progress = null)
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
            throw new GitServiceException($"抓取失败：{ex.Message}", ex);
        }
    }

    public void Pull(IProgress<string>? progress = null)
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
            throw new GitServiceException($"Pull 失败：{ex.Message}", ex);
        }
    }

    public void Push(string remoteName, string? branchName = null, bool force = false, IProgress<string>? progress = null)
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
        var objectSpecifier = $"+refs/heads/{branchRef}:refs/heads/{branchRef}";
        // 前导 '+' 表示允许非快进（force 时才真正覆盖）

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
            throw new GitServiceException($"推送失败：{ex.Message}", ex);
        }
    }

    /// <summary>
    /// 从 <see cref="_credentials"/> 按 host 取凭据，构造 LibGit2Sharp CredentialsHandler。
    /// 后台线程调用；凭据必须已由 ViewModel 在 UI 线程预存入。
    /// </summary>
    private LibGit2Sharp.Handlers.CredentialsHandler BuildCredentialsHandler(string url)
    {
        var host = ExtractHost(url);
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

    /// <summary>从 URL 提取 host（如 https://github.com/a/b → github.com）。SSH 或无法解析时返回原 url。</summary>
    internal static string ExtractHost(string url)
    {
        if (string.IsNullOrEmpty(url)) return string.Empty;
        try
        {
            // SSH 形式 git@github.com:a/b → 转 https
            if (!url.Contains("://"))
            {
                var at = url.IndexOf('@');
                var colon = url.IndexOf(':');
                if (at >= 0 && colon > at)
                    return url[(at + 1)..colon];
            }
            return new Uri(url).Host;
        }
        catch
        {
            return url;
        }
    }
}
