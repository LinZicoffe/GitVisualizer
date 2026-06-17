using GitVisualizer.Models;

namespace GitVisualizer.Services;

/// <summary>
/// GitHub REST API 封装。独立于 <see cref="IGitService"/>（本地 git 操作）。
/// 两者通过 <see cref="ICredentialStore"/> 共享 PAT：登录后 Push/Fetch 自动复用凭据。
/// </summary>
public interface IGitHubService
{
    bool IsAuthenticated { get; }

    /// <summary>当前登录用户名；未登录为 null。</summary>
    string? CurrentUserLogin { get; }

    /// <summary>剩余 API 配额（GitHub X-RateLimit-Remaining）。</summary>
    int RateLimitRemaining { get; }

    /// <summary>用 PAT 验证并获取当前用户信息。成功后 token 写入凭据存储。</summary>
    /// <exception cref="GitHubAuthException">token 无效或被拒绝。</exception>
    Task<GitHubUser> AuthenticateAsync(string token, CancellationToken cancellationToken = default);

    void SignOut();

    Task<IReadOnlyList<GitHubRepository>> ListMyRepositoriesAsync(CancellationToken cancellationToken = default);

    /// <summary>在 GitHub 上创建新仓库。</summary>
    Task<GitHubRepository> CreateRepositoryAsync(CreateRepositoryRequest request, CancellationToken cancellationToken = default);

    /// <summary>校验当前 token 对指定仓库（owner/repo）的访问权限。</summary>
    Task<bool> CanAccessAsync(string fullName, CancellationToken cancellationToken = default);
}

public class GitHubAuthException : Exception
{
    public GitHubAuthException(string message) : base(message) { }
    public GitHubAuthException(string message, Exception inner) : base(message, inner) { }
}

public class GitHubApiException : Exception
{
    public int StatusCode { get; }
    public GitHubApiException(int statusCode, string message) : base(message)
    {
        StatusCode = statusCode;
    }
    public GitHubApiException(int statusCode, string message, Exception inner) : base(message, inner)
    {
        StatusCode = statusCode;
    }
}
