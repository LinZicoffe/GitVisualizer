using GitVisualizer.Models;

namespace GitVisualizer.Services;

/// <summary>
/// 远程管理对话框的宿主回调：由 <see cref="ViewModels.MainViewModel"/> 实现，
/// 提供已包装好 IsBusy/StatusText/Refresh 的网络操作入口。
/// <para>RemoteManagementWindow 需要在对话框内触发 fetch/push 并刷新，
/// 但这些操作涉及 UI 状态，不宜直接由 Service 持有；故通过本接口回调宿主。</para>
/// </summary>
public interface IRemoteManagerHost
{
    /// <summary>抓取指定远程（宿主已包装 IsBusy/凭据/Refresh）。</summary>
    Task FetchAsync(string remoteName);

    /// <summary>推送当前分支到指定远程（宿主已包装 IsBusy/凭据/Refresh）。</summary>
    Task PushAsync(string remoteName);

    /// <summary>触发完整刷新。</summary>
    Task RefreshAsync();
}

/// <summary>
/// 远程网络操作服务：把 Fetch/Pull/Push/远程管理/GitHub 浏览/凭据预取从
/// <c>MainViewModel</c> 抽出，使主 VM 回归「协调器」职责（P1-3 God Object 整改）。
/// <para>实现不持有任何 UI 状态字段（StatusText/IsBusy/Repository 等），
/// 这些由调用方（MainViewModel 的薄包装命令）用 IProgress&lt;string&gt; + try/finally 管理。</para>
/// </summary>
public interface IRemoteOperationsService
{
    /// <summary>抓取远程。内部完成凭据预取；进度与取消由参数传入。</summary>
    Task FetchAsync(string remoteName, bool prune, IProgress<string>? progress, CancellationToken cancellationToken);

    /// <summary>拉取并合并当前分支。</summary>
    Task PullAsync(IProgress<string>? progress, CancellationToken cancellationToken);

    /// <summary>推送当前分支到指定远程。</summary>
    Task PushAsync(string remoteName, string? branchName, bool force, IProgress<string>? progress, CancellationToken cancellationToken);

    /// <summary>打开远程管理对话框，操作经 host 回调。</summary>
    Task OpenRemoteManagerAsync(IRemoteManagerHost host);

    /// <summary>打开 GitHub 仓库浏览/创建/克隆对话框；克隆动作由 onClone 回调（宿主负责切仓库）。</summary>
    Task OpenGitHubBrowserAsync(Func<GitHubRepository, Task> onClone);

    /// <summary>确保指定远程的 HTTPS 凭据已就绪（UI 线程预获取，避免后台 CredentialsHandler 死锁）。</summary>
    Task EnsureCredentialAsync(string remoteName);
}
