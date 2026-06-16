using System;

namespace GitVisualizer.Helpers;

/// <summary>
/// Git 远程 URL 工具：host 提取、HTTPS-only 安全校验、凭据脱敏。
/// 从 <c>LibGit2GitService.ExtractHost</c> 抽离至此，消除 ViewModel 对具体服务实现的依赖（DIP）。
/// </summary>
public static class UrlHelper
{
    /// <summary>从 URL 提取 host（如 https://github.com/a/b → github.com）。SSH 或无法解析时返回原 url。</summary>
    public static string ExtractHost(string url)
    {
        if (string.IsNullOrEmpty(url)) return string.Empty;
        try
        {
            // SSH 形式 git@github.com:a/b → 提取 github.com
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

    /// <summary>
    /// 校验远程/克隆 URL 安全性：仅允许 https 与本地路径；拒绝 http 明文与内嵌 userinfo 的 URL，
    /// 防止 Personal Access Token 经明文信道或钓鱼远程泄漏。
    /// </summary>
    /// <exception cref="ArgumentException">URL 非法或不安全（消息可用于面向用户的提示）。</exception>
    public static void EnsureSafeRemoteUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            throw new ArgumentException("远程 URL 不能为空。");

        // 本地路径（克隆/添加本地仓库或 file://）放行
        if (IsLocalPath(url))
            return;

        if (!url.Contains("://"))
            throw new ArgumentException("仅支持 HTTPS 远程地址（或本地路径）。明文 HTTP 与裸 SSH URL 已拒绝。");

        var schemeEnd = url.IndexOf("://", StringComparison.Ordinal);
        var scheme = url[..schemeEnd];
        if (!string.Equals(scheme, "https", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"仅支持 HTTPS 远程地址（当前协议：{scheme}）。明文 HTTP 会以明文传输凭据，已拒绝。");

        // 拒绝内嵌 userinfo：https://user:token@host/... 是 PAT 泄漏的高危入口
        var rest = url[(schemeEnd + 3)..];
        var at = rest.IndexOf('@');
        var slash = rest.IndexOf('/');
        if (at >= 0 && (slash < 0 || at < slash))
            throw new ArgumentException("URL 中内嵌了用户名/凭据信息（user:pass@host）。请勿在 URL 内放置 token，改用凭据对话框输入。");
    }

    /// <summary>判断是否为本地路径（用于克隆/打开本地仓库或 file:// 协议）。</summary>
    private static bool IsLocalPath(string url)
    {
        if (url.Length >= 7 && url.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
            return true;

        // 非 scheme 形式：Windows 盘符 (C:\ / C:/) / UNC (\\) / POSIX 绝对路径 (/)
        if (url.Length >= 3 && url[1] == ':' && (url[2] == '\\' || url[2] == '/')) return true;
        if (url.StartsWith("\\\\", StringComparison.Ordinal)) return true;
        if (url.StartsWith("/", StringComparison.Ordinal)) return true;
        return false;
    }

    /// <summary>
    /// 脱敏 URL 中的 userinfo，用于错误消息与日志，避免把内嵌 token 打印到弹窗。
    /// 仅剥离 authority 中的 user:pass@ 前缀，保留 host/path 以便定位问题。
    /// </summary>
    public static string RedactUrl(string url)
    {
        if (string.IsNullOrEmpty(url)) return string.Empty;
        try
        {
            var schemeIdx = url.IndexOf("://", StringComparison.Ordinal);
            if (schemeIdx < 0) return url; // SSH/本地路径无 userinfo 需处理
            var rest = url[(schemeIdx + 3)..];
            var at = rest.IndexOf('@');
            var slash = rest.IndexOf('/');
            if (at >= 0 && (slash < 0 || at < slash))
                return url[..(schemeIdx + 3)] + rest[(at + 1)..];
            return url;
        }
        catch
        {
            return url;
        }
    }
}
