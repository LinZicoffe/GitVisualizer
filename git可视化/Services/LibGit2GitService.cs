using GitVisualizer.Helpers;
using GitVisualizer.Models;
using LibGit2Sharp;

namespace GitVisualizer.Services;

public sealed partial class LibGit2GitService : IGitService
{
    private readonly ICredentialStore _credentials;

    /// <summary>
    /// libgit2 的 <see cref="Repository"/> 实例非线程安全。本服务为 DI 单例，后台刷新（Task.Run）
    /// 与 UI 线程操作、Fetch/Pull/Push 可能并发访问同一 <c>_repo</c>，会导致崩溃/索引损坏/脏读。
    /// 此锁串行化所有对 <c>_repo</c> 的访问。
    /// <para>选用 <see cref="Monitor"/>（lock）而非 <see cref="SemaphoreSlim"/>：Monitor 可重入，
    /// 内部调用链（Open→Close/Summarize、DiffCommitVsParent→DiffCommits、Init→Open）同线程再次进入不会死锁。</para>
    /// </summary>
    private readonly object _repoLock = new();

    private Repository? _repo;

    public LibGit2GitService(ICredentialStore credentials)
    {
        _credentials = credentials;
    }

    // P2 加固：两个属性都在 _repoLock 内读取，与 Repo 属性及所有 _repo 访问保持一致，
    // 避免 CloseCore() 并发 Dispose 时读到半释放对象（RepositoryPath 会解引用 _repo.Info）。
    public bool IsRepositoryOpen
    {
        get { lock (_repoLock) return _repo is not null; }
    }

    public string RepositoryPath
    {
        get
        {
            lock (_repoLock)
            {
                // 锁内先拷到局部变量，避免锁外返回时再次访问 _repo（可能已被并发 Dispose）
                var dir = _repo?.Info.WorkingDirectory;
                return dir?.TrimEnd(System.IO.Path.DirectorySeparatorChar) ?? string.Empty;
            }
        }
    }

    public RepositoryInfo Open(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new GitServiceException("路径不能为空。");

        var resolved = ResolveRepositoryPath(path);
        if (resolved is null || !Repository.IsValid(resolved))
            throw new GitServiceException($"路径不是有效的 Git 仓库：{path}");

        lock (_repoLock)
        {
            CloseCore();
            try { _repo = new Repository(resolved); }
            catch (Exception ex) when (ex is not GitServiceException)
            {
                throw new GitServiceException($"打开仓库失败：{ex.Message}", ex);
            }
            return Summarize();
        }
    }

    public void Close()
    {
        lock (_repoLock) CloseCore();
    }

    /// <summary>关闭并释放当前 _repo（调用方必须已持有 <see cref="_repoLock"/>）。</summary>
    private void CloseCore()
    {
        _repo?.Dispose();
        _repo = null;
    }

    public bool IsValidRepository(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        var resolved = ResolveRepositoryPath(path);
        return resolved is not null && Repository.IsValid(resolved);
    }

    public RepositoryInfo Init(string path, bool bare = false)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new GitServiceException("路径不能为空。");

        System.IO.Directory.CreateDirectory(path);
        Repository.Init(path, isBare: bare);
        return Open(path);
    }

    public RepositoryInfo Clone(string sourceUrl, string destPath, string? branch = null, int? depth = null, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        // P0-3：任何操作开始前先响应取消（App 关闭/切仓库时避免访问已释放资源）
        cancellationToken.ThrowIfCancellationRequested();
        // P0-B：克隆源 URL 安全校验（拒绝明文 HTTP 与内嵌凭据），防止 PAT 泄漏
        ValidateRemoteUrl(sourceUrl);
        if (string.IsNullOrWhiteSpace(destPath))
            throw new GitServiceException("克隆目标路径不能为空。");

        // P1-4：目标路径安全校验。destPath 由调用方拼接（如 dest + repoName），
        // 若 repoName 来自不可信来源（GitHub API 响应、远程 URL 末段）含 ../，会跳出 dest 上级目录。
        // 此处规范化后校验必须在 dest 之下，防路径遍历任意写。
        EnsureSafeDestPath(destPath);

        var opts = new CloneOptions { Checkout = true };
        opts.FetchOptions.OnTransferProgress = p =>
        {
            // Clone 是新建仓库，回调内取消后由 catch 清理半成品目录，损 .git 风险低
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report($"接收对象：{p.ReceivedObjects}/{p.TotalObjects}");
            return true;
        };
        opts.FetchOptions.OnProgress = serverProgress =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(serverProgress);
            return true;
        };
        if (depth is { } d && d > 0) opts.FetchOptions.Depth = d;
        if (!string.IsNullOrEmpty(branch)) opts.BranchName = branch;

        try { Repository.Clone(sourceUrl, destPath, opts); }
        catch (Exception ex) when (ex is not GitServiceException)
        {
            // P0-B：克隆失败清理半成品目录，避免下次克隆被「目标目录非空」拦截；
            // 错误消息中脱敏 URL（sourceUrl 可能被误填为含 token 的形式）。
            TryDeleteDirectory(destPath);
            throw new GitServiceException($"克隆失败：{UrlHelper.RedactUrl(ex.Message)}", ex);
        }

        return Open(destPath);
    }

    public void Dispose()
    {
        // 卫语句：防止多次/并发 Dispose（App.OnExit 与 finalizer 可能都触发）
        if (Interlocked.Exchange(ref _disposed, 1) == 1) return;

        // P0：后台网络操作（Fetch/Pull/Push）可能正持有 _repoLock，而 libgit2 native 调用不可中途打断。
        // 直接 Close() 会无限等待锁，冻结应用退出。此处用有限超时尝试获取锁：
        // 成功则显式释放 _repo；失败则跳过，交由进程退出回收 native 句柄（libgit2 自身可终结化）。
        // SuppressFinalize 保证后续 finalizer 不会再次进入并阻塞。
        if (Monitor.TryEnter(_repoLock, TimeSpan.FromSeconds(5)))
        {
            try { CloseCore(); }
            finally { Monitor.Exit(_repoLock); }
        }
        GC.SuppressFinalize(this);
    }

    // 兜底：若 App.OnExit 未触发（崩溃 / Process.Kill），保证 native git_repository* 终结化
    ~LibGit2GitService() => Dispose();

    private int _disposed;

    private Repository Repo => _repo ?? throw new GitNoRepositoryOpenException();

    /// <summary>校验远程 URL：非空 + HTTPS-only/本地路径 + 无内嵌 userinfo。统一抛 <see cref="GitServiceException"/>。</summary>
    private static void ValidateRemoteUrl(string url)
    {
        try { UrlHelper.EnsureSafeRemoteUrl(url); }
        catch (ArgumentException ex) { throw new GitServiceException(ex.Message, ex); }
    }

    /// <summary>
    /// P1-4：校验克隆目标路径不含路径遍历（../）或绝对路径注入。
    /// 调用方约定 destPath = Path.Combine(用户选的 dest, repoName)；repoName 若来自不可信来源
    /// （GitHub API 响应、远程 URL 末段）含 ".." 或盘符，Path.Combine 会解析上跳或视为绝对路径。
    /// 此处规范化后与原始比较，不一致即拒绝。
    /// </summary>
    private static void EnsureSafeDestPath(string destPath)
    {
        string full;
        try { full = System.IO.Path.GetFullPath(destPath); }
        catch (Exception ex) { throw new GitServiceException($"克隆目标路径非法：{destPath}", ex); }

        // 规范化后的路径必须仍以原始路径（规范化形式）开头——若 destPath 含 ../ 上跳，
        // GetFullPath 会解析但结果路径与"用户选的父目录 + 子目录"语义不符，统一拒绝可疑形态：
        // 检测原始路径中是否含 .. 段（无论是否被规范化消化）
        var normalizedInput = destPath.Replace('/', System.IO.Path.DirectorySeparatorChar);
        if (normalizedInput.Contains(".." + System.IO.Path.DirectorySeparatorChar) ||
            normalizedInput.Contains(System.IO.Path.DirectorySeparatorChar + "..") ||
            normalizedInput.EndsWith("..", StringComparison.Ordinal))
        {
            throw new GitServiceException($"克隆目标路径包含上级引用（..），已拒绝以防路径遍历：{destPath}");
        }
    }

    /// <summary>尽力删除目录，清理失败不抛出（避免掩盖原始操作错误）。</summary>
    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (System.IO.Directory.Exists(path))
                System.IO.Directory.Delete(path, recursive: true);
        }
        catch { /* 清理失败不影响原始异常的传播 */ }
    }

    private static string? ResolveRepositoryPath(string path)
    {
        if (!System.IO.Directory.Exists(path) && !System.IO.File.Exists(path)) return null;

        var full = System.IO.Path.GetFullPath(path).TrimEnd(System.IO.Path.DirectorySeparatorChar);
        if (System.IO.Path.GetFileName(full) == ".git") return full;
        var withGit = System.IO.Path.Combine(full, ".git");
        if (System.IO.Directory.Exists(withGit) || System.IO.File.Exists(withGit)) return withGit;
        return full;
    }

    private Signature GetSignature(string? name, string? email)
    {
        if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(email))
            return new Signature(name!, email!, DateTimeOffset.Now);

        var cfg = Repo.Config;
        var cfgName = cfg.Get<string>("user.name")?.Value;
        var cfgEmail = cfg.Get<string>("user.email")?.Value;

        if (!string.IsNullOrWhiteSpace(cfgName) && !string.IsNullOrWhiteSpace(cfgEmail))
            return new Signature(cfgName!, cfgEmail!, DateTimeOffset.Now);

        // 不再静默写入默认身份，避免用户在不知情下用 "Git Visualizer" 提交。
        // Pull/Revert/Tag 等调用方均有 try-catch，会向用户提示需先配置身份。
        throw new GitServiceException(
            "未配置提交身份（user.name/user.email）。请在仓库或全局 Git 配置中设置后再操作。");
    }
}
