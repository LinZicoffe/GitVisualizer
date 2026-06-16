namespace GitVisualizer.Services;

/// <summary>一条 HTTPS 凭据：用户名 + 访问令牌（GitHub 需用 Personal Access Token，非密码）。</summary>
public sealed record GitCredential(string Username, string Token);

/// <summary>
/// 凭据存储抽象。按 host（如 github.com）缓存 HTTPS 凭据。
/// 默认实现 <see cref="InMemoryCredentialStore"/> 仅会话内有效，不落盘。
/// 未来可替换为 Windows Credential Manager 等持久化实现。
/// </summary>
public interface ICredentialStore
{
    /// <summary>获取指定 host 的凭据；不存在返回 null。</summary>
    GitCredential? Get(string host);

    /// <summary>设置/覆盖指定 host 的凭据。</summary>
    void Set(string host, GitCredential credential);

    /// <summary>清除指定 host 的凭据。</summary>
    void Clear(string host);
}

/// <summary>
/// 进程内存凭据存储。线程安全（并发字典）。
/// 设计动机：LibGit2Sharp 的 CredentialsHandler 在后台线程触发，无法直接弹 WPF 对话框；
/// 因此 ViewModel 在 UI 线程预获取凭据并存入此处，后台线程只读取。
/// </summary>
public sealed class InMemoryCredentialStore : ICredentialStore
{
    private readonly Dictionary<string, GitCredential> _store = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();

    public GitCredential? Get(string host)
    {
        lock (_lock)
        {
            return _store.TryGetValue(host, out var c) ? c : null;
        }
    }

    public void Set(string host, GitCredential credential)
    {
        lock (_lock)
        {
            _store[host] = credential;
        }
    }

    public void Clear(string host)
    {
        lock (_lock)
        {
            _store.Remove(host);
        }
    }
}
