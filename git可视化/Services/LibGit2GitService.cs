using GitVisualizer.Models;
using LibGit2Sharp;

namespace GitVisualizer.Services;

public sealed partial class LibGit2GitService : IGitService
{
    private readonly ICredentialStore _credentials;
    private Repository? _repo;

    public LibGit2GitService(ICredentialStore credentials)
    {
        _credentials = credentials;
    }

    public bool IsRepositoryOpen => _repo is not null;

    public string RepositoryPath => _repo?.Info.WorkingDirectory?.TrimEnd(System.IO.Path.DirectorySeparatorChar) ?? string.Empty;

    public RepositoryInfo Open(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new GitServiceException("路径不能为空。");

        var resolved = ResolveRepositoryPath(path);
        if (resolved is null || !Repository.IsValid(resolved))
            throw new GitServiceException($"路径不是有效的 Git 仓库：{path}");

        Close();
        try { _repo = new Repository(resolved); }
        catch (Exception ex) when (ex is not GitServiceException)
        {
            throw new GitServiceException($"打开仓库失败：{ex.Message}", ex);
        }
        return Summarize();
    }

    public void Close()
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

    public RepositoryInfo Clone(string sourceUrl, string destPath, string? branch = null, int? depth = null, IProgress<string>? progress = null)
    {
        if (string.IsNullOrWhiteSpace(sourceUrl))
            throw new GitServiceException("克隆源 URL 不能为空。");
        if (string.IsNullOrWhiteSpace(destPath))
            throw new GitServiceException("克隆目标路径不能为空。");

        var opts = new CloneOptions { Checkout = true };
        opts.FetchOptions.OnTransferProgress = p =>
        {
            progress?.Report($"接收对象：{p.ReceivedObjects}/{p.TotalObjects}");
            return true;
        };
        opts.FetchOptions.OnProgress = serverProgress =>
        {
            progress?.Report(serverProgress);
            return true;
        };
        if (depth is { } d && d > 0) opts.FetchOptions.Depth = d;
        if (!string.IsNullOrEmpty(branch)) opts.BranchName = branch;

        try { Repository.Clone(sourceUrl, destPath, opts); }
        catch (Exception ex) when (ex is not GitServiceException)
        {
            throw new GitServiceException($"克隆失败：{ex.Message}", ex);
        }

        return Open(destPath);
    }

    public void Dispose() => Close();

    private Repository Repo => _repo ?? throw new GitNoRepositoryOpenException();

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
