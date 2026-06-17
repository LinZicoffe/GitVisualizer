using GitVisualizer.Helpers;
using Xunit;

namespace GitVisualizer.Tests;

/// <summary>
/// UrlHelper 安全校验与脱敏的单元测试。
/// 覆盖 HTTPS 白名单、大小写、内嵌凭据拒绝、SCP/SSH/file:///UNC 拒绝、本地路径放行、RedactUrl。
/// 这是 P0-6/P1-3 安全加固的关键回归保护：任何对 UrlHelper 的后续改动都不得破坏这些用例。
/// </summary>
public class UrlHelperTests
{
    // ── EnsureSafeRemoteUrl：应放行 ──

    [Theory]
    [InlineData("https://github.com/a/b")]
    [InlineData("https://github.com/a/b.git")]
    [InlineData("https://gitlab.com/group/sub/repo")]
    public void ValidHttps_Passes(string url)
        => UrlHelper.EnsureSafeRemoteUrl(url);

    [Theory]
    [InlineData("HTTPS://github.com/a/b")]      // 大写 scheme
    [InlineData("hTTps://github.com/a/b")]      // 混合大小写
    [InlineData("  https://github.com/a/b")]    // 前导空白（EnsureSafeRemoteUrl 内部 Trim）
    public void Https_CaseInsensitive_Passes(string url)
        => UrlHelper.EnsureSafeRemoteUrl(url);

    [Theory]
    [InlineData("C:\\repos\\project")]          // Windows 盘符反斜杠
    [InlineData("D:/repos/project")]            // Windows 盘符正斜杠
    [InlineData("/home/user/repo")]             // POSIX 绝对路径
    public void LocalPaths_Pass(string url)
        => UrlHelper.EnsureSafeRemoteUrl(url);

    // ── EnsureSafeRemoteUrl：应拒绝 ──

    [Theory]
    [InlineData("")]                            // 空
    [InlineData("   ")]                         // 纯空白
    public void Empty_Throws(string url)
        => Assert.Throws<ArgumentException>(() => UrlHelper.EnsureSafeRemoteUrl(url));

    [Theory]
    [InlineData("http://github.com/a/b")]       // 明文 HTTP
    [InlineData("HTTP://github.com/a/b")]       // 大写 HTTP
    public void PlaintextHttp_Throws(string url)
        => Assert.Throws<ArgumentException>(() => UrlHelper.EnsureSafeRemoteUrl(url));

    [Theory]
    [InlineData("https://token@github.com/a/b")]        // 仅 token
    [InlineData("https://user:pass@github.com/a/b")]    // user:pass
    [InlineData("https://user:@github.com/a/b")]        // 空 pass 仍算 userinfo
    public void EmbeddedCredentials_Throws(string url)
        => Assert.Throws<ArgumentException>(() => UrlHelper.EnsureSafeRemoteUrl(url));

    [Theory]
    [InlineData("git@github.com:org/repo.git")] // SCP 形式（无 ://）
    [InlineData("ssh://git@github.com/o/r")]    // ssh scheme
    [InlineData("git://github.com/o/r")]        // git scheme
    public void SshAndScp_Throws(string url)
        => Assert.Throws<ArgumentException>(() => UrlHelper.EnsureSafeRemoteUrl(url));

    [Theory]
    [InlineData("file:///C:/Users/x/repo")]     // file:// 本地 URI
    [InlineData("file://server/share/repo")]    // file:// UNC
    public void FileScheme_Throws(string url)
        => Assert.Throws<ArgumentException>(() => UrlHelper.EnsureSafeRemoteUrl(url));

    [Theory]
    [InlineData("\\\\attacker\\share\\repo")]   // UNC（SMB 出站泄漏 NTLM）
    [InlineData("\\\\127.0.0.1\\c$\\x")]        // UNC 管理共享
    public void UncPath_Throws(string url)
        => Assert.Throws<ArgumentException>(() => UrlHelper.EnsureSafeRemoteUrl(url));

    [Fact]
    public void MalformedUrl_Throws()
        => Assert.Throws<ArgumentException>(() => UrlHelper.EnsureSafeRemoteUrl("not a url at all"));

    // ── ExtractHost ──

    [Theory]
    [InlineData("https://github.com/a/b", "github.com")]
    [InlineData("https://gitlab.com/g/s/r", "gitlab.com")]
    public void ExtractHost_Https(string url, string expected)
        => Assert.Equal(expected, UrlHelper.ExtractHost(url));

    [Fact]
    public void ExtractHost_ScpForm()
        => Assert.Equal("github.com", UrlHelper.ExtractHost("git@github.com:org/repo.git"));

    [Fact]
    public void ExtractHost_Unparseable_ReturnsEmpty()
        => Assert.Equal(string.Empty, UrlHelper.ExtractHost("garbage"));

    [Fact]
    public void ExtractHost_Empty_ReturnsEmpty()
        => Assert.Equal(string.Empty, UrlHelper.ExtractHost(""));

    // ── RedactUrl ──

    [Theory]
    [InlineData("https://token@github.com/a/b", "github.com")]
    [InlineData("https://user:pass@gitlab.com/g/r", "gitlab.com")]
    public void RedactUrl_StripsUserInfo(string url, string expectedHost)
    {
        var redacted = UrlHelper.RedactUrl(url);
        Assert.Contains(expectedHost, redacted);
        // 不得再含 userinfo 标识（@ 之前部分）
        Assert.DoesNotContain("token@", redacted);
        Assert.DoesNotContain("user:pass@", redacted);
    }

    [Theory]
    [InlineData("https://github.com/a/b")]      // 无 userinfo：原样
    [InlineData("https://github.com/a/b?x=1")]  // 含 query：原样
    public void RedactUrl_NoUserInfo_ReturnsAsIs(string url)
    {
        var redacted = UrlHelper.RedactUrl(url);
        Assert.Equal(url, redacted);
    }

    [Fact]
    public void RedactUrl_PlaintextErrorMessage_ReturnsAsIs()
    {
        // LibGit2Sharp 错误消息是纯文本而非 URL，RedactUrl 解析失败应原样返回
        var msg = "拉取失败：无法连接到远程仓库";
        Assert.Equal(msg, UrlHelper.RedactUrl(msg));
    }

    [Fact]
    public void RedactUrl_Empty_ReturnsEmpty()
        => Assert.Equal(string.Empty, UrlHelper.RedactUrl(""));
}
