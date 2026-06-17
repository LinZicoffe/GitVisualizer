using System;

namespace GitVisualizer.Helpers;

/// <summary>
/// Git 远程 URL 工具：host 提取、HTTPS-only 安全校验、凭据脱敏。
/// 从 <c>LibGit2GitService.ExtractHost</c> 抽离至此，消除 ViewModel 对具体服务实现的依赖（DIP）。
/// <para>P0-6/P1-3 加固：校验与脱敏基于 <see cref="Uri"/> 规范化，
/// 覆盖大小写混合、IDN 同形、多 @、fragment 等手撜字符串易漏的绕过；
/// UNC（\\server）与 file:// 显式拒绝，避免 SMB 出站泄漏 NTLM 哈希。</para>
/// </summary>
public static class UrlHelper
{
    /// <summary>
    /// 从 URL 提取 host（如 https://github.com/a/b → github.com）。
    /// SCP 形式 git@github.com:a/b 也支持（提取 github.com）；无法解析时返回空串（不再回退原 url，
    /// 避免把完整 URL 当 host 误用于凭据查询键）。
    /// </summary>
    public static string ExtractHost(string url)
    {
        if (string.IsNullOrEmpty(url)) return string.Empty;

        // SSH/SCP 形式 git@github.com:a/b —— 第一个 @ 与其后第一个 : 之间是 host
        if (!url.Contains("://"))
        {
            var at = url.IndexOf('@');
            var colon = url.IndexOf(':');
            if (at >= 0 && colon > at)
                return url[(at + 1)..colon];
            // 既无 :// 也非 SCP：无法可靠提取 host
            return string.Empty;
        }

        try
        {
            return new Uri(url).Host;
        }
        catch
        {
            return string.Empty;
        }
    }

    /// <summary>
    /// 校验远程/克隆 URL 安全性：仅允许 https 与本地盘符/POSIX 绝对路径；
    /// 拒绝明文 http、内嵌 userinfo 的 URL、UNC 网络路径、file:// 协议。
    /// 防止 Personal Access Token 经明文信道、钓鱼远程或 SMB 出站泄漏。
    /// </summary>
    /// <exception cref="ArgumentException">URL 非法或不安全（消息可用于面向用户的提示）。</exception>
    public static void EnsureSafeRemoteUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            throw new ArgumentException("远程 URL 不能为空。");

        url = url.Trim();

        // 本地路径分支（含对 UNC/file:// 的显式拒绝）
        if (IsLocalPath(url)) return;

        // 必须是合法的绝对 URI（Uri.TryCreate 会规范化大小写、IDN punycode 等）
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            throw new ArgumentException("仅支持 HTTPS 远程地址（或本地路径）。明文 HTTP 与裸 SSH URL 已拒绝。");

        // 协议白名单：仅 https
        if (!string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"仅支持 HTTPS 远程地址（当前协议：{uri.Scheme}）。明文 HTTP 会以明文传输凭据，已拒绝。");

        // 拒绝内嵌 userinfo：https://user:token@host/... 或 https://token@host/...
        // Uri.UserInfo 已涵盖 user、user:pass、user: 三种形式，且 Uri 解析后稳定可靠。
        if (!string.IsNullOrEmpty(uri.UserInfo))
            throw new ArgumentException("URL 中内嵌了用户名/凭据信息（user:pass@host）。请勿在 URL 内放置 token，改用凭据对话框输入。");
    }

    /// <summary>
    /// 判断是否为允许的本地路径形式。
    /// <para>注意：UNC（\\server\share）与 file:// 虽属"本地协议"，但在此处显式 <b>拒绝</b>——
    /// 前者会触发 SMB 出站泄漏 NTLM 哈希，后者可被滥用为本地文件 SSRF。两者均抛
    /// <see cref="ArgumentException"/> 而非返回 false，便于调用方统一向用户解释。</para>
    /// </summary>
    private static bool IsLocalPath(string url)
    {
        // UNC 路径（\\server\share）：显式拒绝。SMB 出站会在未经认证的情况下向任意主机发送
        // NTLMv2 握手，是经典的 responder/中继攻击向量。
        if (url.StartsWith("\\\\", StringComparison.Ordinal))
            throw new ArgumentException("不允许使用 UNC 网络路径（\\\\server\\share）作为远程地址，可能导致凭据哈希泄漏。");

        // file://：显式拒绝。克隆流程不应访问本地 file URI（请用「打开仓库」功能），
        // 且 file:// 可指向任意本地路径或 UNC，存在滥用面。
        if (url.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("不允许使用 file:// 作为克隆/远程地址。请用「打开仓库」访问本地仓库。");

        // Windows 盘符绝对路径：C:\ / D:/
        if (url.Length >= 3 && url[1] == ':' && (url[2] == '\\' || url[2] == '/')) return true;

        // POSIX 绝对路径：/（Windows 上少见，但保留兼容）
        if (url.StartsWith("/", StringComparison.Ordinal)) return true;

        return false;
    }

    /// <summary>
    /// 脱敏 URL 中的 userinfo，用于错误消息与日志，避免把内嵌 token 打印到弹窗。
    /// 基于 <see cref="Uri"/> 解析：能识别 userinfo 即剥离 user[:pass]@，仅保留 scheme://host/path?query#fragment。
    /// </summary>
    public static string RedactUrl(string url)
    {
        if (string.IsNullOrEmpty(url)) return string.Empty;

        try
        {
            if (Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.UserInfo))
            {
                // 用 UriBuilder 重建：清空 UserInfo，保留其余所有部分
                var b = new UriBuilder(uri) { UserName = string.Empty, Password = string.Empty };
                // UriBuilder.ToString() 会保留 scheme/host/port/path/query/fragment
                return b.ToString();
            }
        }
        catch
        {
            // 解析失败（如 LibGit2Sharp 错误消息是纯文本而非 URL）：原样返回，尽力脱敏失败不掩盖原始信息
        }

        return url;
    }
}
