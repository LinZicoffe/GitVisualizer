namespace GitVisualizer.Models;

public sealed class DiffLineModel
{
    public DiffLineType Type { get; init; }

    /// <summary>旧文件中的行号（Context/Deleted 有效）。</summary>
    public int OldLineNumber { get; init; }

    /// <summary>新文件中的行号（Context/Added 有效）。</summary>
    public int NewLineNumber { get; init; }

    public string Content { get; init; } = string.Empty;
}

public enum DiffLineType
{
    /// <summary>上下文（无变化）。</summary>
    Context,

    /// <summary>新增行。</summary>
    Added,

    /// <summary>删除行。</summary>
    Deleted,

    /// <summary>Hunk 头（@@ -1,3 +1,4 @@）。</summary>
    HunkHeader,

    /// <summary>文件头（diff --git / --- a/ / +++ b/）。</summary>
    FileHeader
}
