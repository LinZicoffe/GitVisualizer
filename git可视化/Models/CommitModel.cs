namespace GitVisualizer.Models;

/// <summary>提交显示模型（用于历史列表与详情）。</summary>
public sealed class CommitModel
{
    public string Sha { get; init; } = string.Empty;

    private string? _shaShort;
    /// <summary>短 SHA（前 7 位）。GetHistory 在构造时预算；未预算时回退计算。</summary>
    public string ShaShort
    {
        get => _shaShort ?? (Sha.Length >= 7 ? Sha[..7] : Sha);
        init => _shaShort = value;
    }

    public string Message { get; init; } = string.Empty;

    private string? _title;
    /// <summary>提交标题（首行）。GetHistory 在构造时预算；未预算时回退计算。</summary>
    public string Title
    {
        get => _title ?? FirstLine();
        init => _title = value;
    }

    private string? _body;
    /// <summary>提交正文（标题之后的描述）。GetHistory 在构造时预算；未预算时回退计算。</summary>
    public string Body
    {
        get => _body ?? BodyAfterTitle();
        init => _body = value;
    }

    private string FirstLine()
    {
        var nl = Message.IndexOf('\n');
        return nl < 0 ? Message : Message[..nl].TrimEnd();
    }

    private string BodyAfterTitle()
    {
        var nl = Message.IndexOf('\n');
        return nl < 0 ? string.Empty : Message[(nl + 1)..].TrimStart();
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
