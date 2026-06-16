namespace GitVisualizer.Models;

/// <summary>提交显示模型（用于历史列表与详情）。</summary>
public sealed class CommitModel
{
    public string Sha { get; init; } = string.Empty;
    public string ShaShort => Sha.Length >= 7 ? Sha[..7] : Sha;

    public string Message { get; init; } = string.Empty;

    /// <summary>提交标题（首行）。</summary>
    public string Title
    {
        get
        {
            var nl = Message.IndexOf('\n');
            return nl < 0 ? Message : Message[..nl].TrimEnd();
        }
    }

    /// <summary>提交正文（标题之后的描述）。</summary>
    public string Body
    {
        get
        {
            var nl = Message.IndexOf('\n');
            return nl < 0 ? string.Empty : Message[(nl + 1)..].TrimStart();
        }
    }

    public string AuthorName { get; init; } = string.Empty;
    public string AuthorEmail { get; init; } = string.Empty;
    public DateTimeOffset AuthorDate { get; init; }

    public string CommitterName { get; init; } = string.Empty;
    public string CommitterEmail { get; init; } = string.Empty;
    public DateTimeOffset CommitDate { get; init; }

    /// <summary>父提交 SHA 列表（合并提交有 2 个）。</summary>
    public IReadOnlyList<string> Parents { get; init; } = Array.Empty<string>();

    /// <summary>指向该提交的引用（分支/标签）名集合，用于图形化展示 decorate。</summary>
    public IReadOnlyList<string> Refs { get; set; } = Array.Empty<string>();

    /// <summary>历史图列号（0=最左），由 lane 算法填充。</summary>
    public int Lane { get; set; } = -1;

    /// <summary>本节点在图形中的颜色索引（按 lane 取色）。</summary>
    public int ColorIndex => Lane < 0 ? 0 : Lane;

    /// <summary>头像种子（用 author email 的 hash 决定颜色）。</summary>
    public int AvatarSeed => (AuthorEmail?.GetHashCode() ?? 0) & 0x7FFFFFFF;
}
