using GitVisualizer.Helpers;
using GitVisualizer.Models;

namespace GitVisualizer.Services;

/// <summary>
/// <see cref="IRemoteOperationsService"/> 的默认实现。
/// 从 MainViewModel 抽离的纯远程网络操作：不持有 UI 状态，所有进度/取消经参数传入，
/// 刷新与切仓库经回调（IRemoteManagerHost / onClone）交还宿主。
/// </summary>
public sealed class RemoteOperationsService : IRemoteOperationsService
{
    private readonly IGitService _git;
    private readonly IDialogService _dialogs;
    private readonly ICredentialStore _credentials;
    private readonly IGitHubService _github;

    public RemoteOperationsService(
        IGitService git,
        IDialogService dialogs,
        ICredentialStore credentials,
        IGitHubService github)
    {
        _git = git;
        _dialogs = dialogs;
        _credentials = credentials;
        _github = github;
    }

    public async Task FetchAsync(string remoteName, bool prune, IProgress<string>? progress, CancellationToken cancellationToken)
    {
        if (!_git.IsRepositoryOpen) return;

        // 凭据预取必须在 UI 线程（弹模态框），故在 Task.Run 之前 await
        await EnsureCredentialAsync(remoteName);

        await Task.Run(() => _git.Fetch(remoteName, prune, progress, cancellationToken), cancellationToken);
    }

    public async Task PullAsync(IProgress<string>? progress, CancellationToken cancellationToken)
    {
        if (!_git.IsRepositoryOpen) return;

        await EnsureCredentialForCurrentUpstreamAsync();

        await Task.Run(() => _git.Pull(progress, cancellationToken), cancellationToken);
    }

    public async Task PushAsync(string remoteName, string? branchName, bool force, IProgress<string>? progress, CancellationToken cancellationToken)
    {
        if (!_git.IsRepositoryOpen) return;

        // 注意：force 的危险确认（ConfirmDanger）属 UI 决策，由调用方（MainViewModel 薄包装）完成。
        // 本方法假定 force 已被用户确认。
        await EnsureCredentialAsync(remoteName);

        await Task.Run(() => _git.Push(remoteName, branchName, force, progress, cancellationToken), cancellationToken);
    }

    public async Task OpenRemoteManagerAsync(IRemoteManagerHost host)
    {
        if (!_git.IsRepositoryOpen) return;
        await _dialogs.ShowRemoteManagerAsync(
            _git,
            r => host.FetchAsync(r),
            r => host.PushAsync(r),
            host.RefreshAsync);
    }

    public async Task OpenGitHubBrowserAsync(Func<GitHubRepository, Task> onClone)
    {
        if (!_github.IsAuthenticated)
            throw new InvalidOperationException("未登录 GitHub，请先登录。");

        await _dialogs.ShowGitHubBrowserAsync(_github, onClone);
    }

    /// <summary>
    /// 确保指定远程的凭据已就绪（UI 线程预获取，避免后台线程弹窗死锁）。
    /// 方法体内均为同步逻辑（读 remote、弹模态框），无 await，故以返回 Task 的同步形式实现，
    /// 避免无意义的 <c>async/await Task.CompletedTask</c> 死代码。
    /// </summary>
    public Task EnsureCredentialAsync(string remoteName)
    {
        RemoteInfo? remote = null;
        try { remote = _git.GetRemotes().FirstOrDefault(r => r.Name == remoteName); }
        catch (GitServiceException) { /* 仓库未就绪：跳过凭据预取，不阻塞后续网络操作 */ }

        if (remote is null) return Task.CompletedTask;
        // 通过 UrlHelper 解析 host，而非依赖具体类 LibGit2GitService（DIP）。
        var host = UrlHelper.ExtractHost(remote.Url);
        if (string.IsNullOrEmpty(host)) return Task.CompletedTask;

        if (_credentials.Get(host) is null)
        {
            var cred = _dialogs.PromptCredential(host, Environment.UserName);
            if (cred is null) throw new GitServiceException("用户取消了凭据输入。");
            _credentials.Set(host, new GitCredential(cred.Value.username, cred.Value.token));
        }
        return Task.CompletedTask;
    }

    /// <summary>当前分支的上游远程凭据（Pull 用）。</summary>
    private Task EnsureCredentialForCurrentUpstreamAsync()
    {
        string? upstreamRemote = null;
        try
        {
            // 读取当前分支的 tracked remote 名 —— 借助 GetBranches
            var head = _git.GetBranches().FirstOrDefault(b => b.IsHead);
            upstreamRemote = head?.Upstream?.Split('/', StringSplitOptions.None).FirstOrDefault();
        }
        catch (GitServiceException) { /* 仓库未就绪：跳过 */ }

        return string.IsNullOrEmpty(upstreamRemote)
            ? Task.CompletedTask
            : EnsureCredentialAsync(upstreamRemote);
    }
}
