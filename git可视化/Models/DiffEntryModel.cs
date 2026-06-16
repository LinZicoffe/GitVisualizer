namespace GitVisualizer.Models;

/// <summary>一个文件的完整 Diff（多行）。</summary>
public sealed class DiffEntryModel
{
    /// <summary>相对仓库根的路径。</summary>
    public string Path { get; init; } = string.Empty;

    /// <summary>旧路径（重命名时）。</summary>
    public string? OldPath { get; init; }

    public ChangeKind Kind { get; init; }

    /// <summary>增加行数。</summary>
    public int LinesAdded { get; init; }

    /// <summary>删除行数。</summary>
    public int LinesDeleted { get; init; }

    /// <summary>是否二进制。</summary>
    public bool IsBinary { get; init; }

    /// <summary>原始 patch 文本（空为二进制）。</summary>
    public string Patch { get; init; } = string.Empty;

    /// <summary>解析后的行列表（供行级 Diff 视图绑定）。</summary>
    public IReadOnlyList<DiffLineModel> Lines { get; init; } = Array.Empty<DiffLineModel>();
}

/// <summary>LibGit2Sharp.ChangeKind 的本地副本，避免 View 层依赖库。</summary>
public enum ChangeKind
{
    Unmodified,
    Added,
    Deleted,
    Modified,
    Renamed,
    Copied,
    Ignored,
    Untracked,
    TypeChanged,
    Unreadable,
    Conflicted
}
