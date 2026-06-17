using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GitVisualizer.Models;

namespace GitVisualizer.Services;

/// <summary>
/// GitHub REST API 的 HttpClient 实现。
/// PAT 登录后写入 <see cref="ICredentialStore"/>（host=github.com），供 LibGit2Sharp Push/Fetch 复用。
/// </summary>
public sealed class GitHubService : IGitHubService, IDisposable
{
    private const string Host = "github.com";
    private const string ApiBase = "https://api.github.com";
    private const string UserAgent = "GitVisualizer";

    private readonly HttpClient _http = new();
    private readonly ICredentialStore _credentials;
    private readonly JsonSerializerOptions _json = new() { PropertyNameCaseInsensitive = true };

    private string? _token;
    private string? _currentUserLogin;
    private int _rateLimitRemaining = -1;

    public GitHubService(ICredentialStore credentials)
    {
        _credentials = credentials;
        _http.Timeout = TimeSpan.FromSeconds(30);
        _http.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
    }

    public bool IsAuthenticated => _token is not null && _currentUserLogin is not null;
    public string? CurrentUserLogin => _currentUserLogin;
    public int RateLimitRemaining => _rateLimitRemaining;

    public async Task<GitHubUser> AuthenticateAsync(string token, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token))
            throw new GitHubAuthException("Token 不能为空。");

        var cleaned = token.Trim();
        using var req = new HttpRequestMessage(HttpMethod.Get, $"{ApiBase}/user");
        ApplyAuth(req, cleaned);

        // P0-3：HttpClient 透传 CT，登录期间用户关窗/取消可即时中断网络 IO
        using var resp = await _http.SendAsync(req, cancellationToken).ConfigureAwait(false);
        CaptureRateLimit(resp);
        var body = await resp.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        if (!resp.IsSuccessStatusCode)
        {
            if (resp.StatusCode == System.Net.HttpStatusCode.Unauthorized
                || resp.StatusCode == System.Net.HttpStatusCode.Forbidden)
                throw new GitHubAuthException("Token 无效或权限不足。请检查是否生成了带 repo 权限的 Token。");
            throw new GitHubApiException((int)resp.StatusCode,
                $"GitHub 返回 {(int)resp.StatusCode}：{ExtractMessage(body)}");
        }

        var user = JsonSerializer.Deserialize<GitHubUser>(body, _json)
            ?? throw new GitHubAuthException("无法解析用户信息。");

        // 登录成功：缓存 token + 写入凭据存储（供 Push/Fetch 复用）
        _token = cleaned;
        _currentUserLogin = user.Login;
        _credentials.Set(Host, new GitCredential(user.Login, cleaned));
        return user;
    }

    public void SignOut()
    {
        _token = null;
        _currentUserLogin = null;
        _credentials.Clear(Host);
    }

    public async Task<IReadOnlyList<GitHubRepository>> ListMyRepositoriesAsync(CancellationToken cancellationToken = default)
    {
        EnsureAuthenticated();
        // type=owner 只要自己名下的；sort=updated 让最近活跃的排前面
        using var req = new HttpRequestMessage(HttpMethod.Get,
            $"{ApiBase}/user/repos?type=owner&sort=updated&direction=desc&per_page=100");
        ApplyAuth(req, _token!);
        using var resp = await _http.SendAsync(req, cancellationToken).ConfigureAwait(false);
        CaptureRateLimit(resp);
        var body = await resp.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        EnsureSuccess(resp, body);

        return JsonSerializer.Deserialize<List<GitHubRepository>>(body, _json)
            ?? new List<GitHubRepository>();
    }

    public async Task<GitHubRepository> CreateRepositoryAsync(CreateRepositoryRequest request, CancellationToken cancellationToken = default)
    {
        EnsureAuthenticated();
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new GitHubApiException(0, "仓库名不能为空。");

        using var req = new HttpRequestMessage(HttpMethod.Post, $"{ApiBase}/user/repos");
        ApplyAuth(req, _token!);
        req.Content = JsonContent.Create(request);

        using var resp = await _http.SendAsync(req, cancellationToken).ConfigureAwait(false);
        CaptureRateLimit(resp);
        var body = await resp.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        if (!resp.IsSuccessStatusCode)
        {
            if ((int)resp.StatusCode == 422)
                throw new GitHubApiException(422, $"仓库名已存在或非法：{ExtractMessage(body)}");
            EnsureSuccess(resp, body);
        }

        return JsonSerializer.Deserialize<GitHubRepository>(body, _json)
            ?? throw new GitHubApiException((int)resp.StatusCode, "无法解析创建结果。");
    }

    public async Task<bool> CanAccessAsync(string fullName, CancellationToken cancellationToken = default)
    {
        EnsureAuthenticated();
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"{ApiBase}/repos/{fullName}");
            ApplyAuth(req, _token!);
            using var resp = await _http.SendAsync(req, cancellationToken).ConfigureAwait(false);
            CaptureRateLimit(resp);
            return resp.IsSuccessStatusCode;
        }
        // 仅吞网络层故障（无网络/超时）——视为不可达返回 false；
        // 其他异常（含意外的协议错误）向上抛，避免掩盖真实问题。
        catch (HttpRequestException) { return false; }
        catch (TaskCanceledException) { return false; }
    }

    public void Dispose()
    {
        // 卫语句：防止多次/并发 Dispose
        if (Interlocked.Exchange(ref _disposed, 1) == 1) return;
        _http.Dispose();
        // P0-5：缩短 PAT 在托管堆的留存窗口（OnExit 只 Dispose 不 SignOut，
        // 此前 token 会一直留到进程结束，可被内存转储恢复）
        _token = null;
        _currentUserLogin = null;
        GC.SuppressFinalize(this);
    }

    private int _disposed;

    // ── 辅助 ──

    private void EnsureAuthenticated()
    {
        if (!IsAuthenticated)
            throw new GitHubAuthException("尚未登录 GitHub。请先在菜单中登录。");
    }

    private void ApplyAuth(HttpRequestMessage req, string token)
    {
        req.Headers.Authorization = new AuthenticationHeaderValue("token", token);
    }

    private void CaptureRateLimit(HttpResponseMessage resp)
    {
        if (resp.Headers.TryGetValues("X-RateLimit-Remaining", out var values)
            && int.TryParse(values.FirstOrDefault(), out var remaining))
        {
            _rateLimitRemaining = remaining;
        }
    }

    private static void EnsureSuccess(HttpResponseMessage resp, string body)
    {
        if (!resp.IsSuccessStatusCode)
            throw new GitHubApiException((int)resp.StatusCode,
                $"GitHub 返回 {(int)resp.StatusCode}：{ExtractMessage(body)}");
    }

    /// <summary>
    /// 从错误响应体提取 message 字段。失败时返回固定文案而非原始 body——
    /// body 可能过大或含意外内容，不应直接回显到弹窗。
    /// </summary>
    private static string ExtractMessage(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("message", out var msg))
                return msg.GetString() ?? "GitHub 返回未知错误。";
            return "GitHub 返回未知错误。";
        }
        catch
        {
            return "GitHub 返回了无法解析的响应。";
        }
    }
}
