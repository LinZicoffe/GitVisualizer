namespace GitVisualizer.Models;

/// <summary>分支显示模型。</summary>
public sealed class BranchModel
{
    public string Name { get; init; } = string.Empty;

    /// <summary>简化显示名（去掉 refs/heads/ 前缀）。LibGit2Sharp 的 FriendlyName 已是简化名。</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>是否为当前 HEAD。</summary>
    public bool IsHead { get; init; }

    /// <summary>是否远程跟踪分支。</summary>
    public bool IsRemote { get; init; }

    /// <summary>上游跟踪的远程分支名（如 origin/main）。</summary>
    public string? Upstream { get; init; }

    /// <summary>领先上游的提交数。</summary>
    public int AheadBy { get; init; }

    /// <summary>落后上游的提交数。</summary>
    public int BehindBy { get; init; }

    /// <summary>最新提交 SHA。</summary>
    public string TipSha { get; init; } = string.Empty;

    /// <summary>最新提交消息（简短）。</summary>
    public string TipMessage { get; init; } = string.Empty;

    /// <summary>最近提交时间。</summary>
    public DateTimeOffset TipDate { get; init; }
}
