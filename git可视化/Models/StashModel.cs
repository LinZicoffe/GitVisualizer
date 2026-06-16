namespace GitVisualizer.Models;

/// <summary>储藏条目显示模型。</summary>
public sealed class StashModel
{
    /// <summary>储藏在栈中的索引（0 = 最新）。</summary>
    public int Index { get; init; }

    /// <summary>储藏 SHA。</summary>
    public string Sha { get; init; } = string.Empty;

    /// <summary>标题（@WIP 或自定义消息）。</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>创建时间。</summary>
    public DateTimeOffset Date { get; init; }

    /// <summary>原始分支名。</summary>
    public string? BranchName { get; init; }
}
