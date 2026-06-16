namespace GitVisualizer.Models;

/// <summary>仓库元信息：用于显示当前打开的仓库路径、HEAD 分支、HEAD 提交等。</summary>
public sealed class RepositoryInfo
{
    /// <summary>仓库本地路径（含 .git 的目录父级）。</summary>
    public string Path { get; init; } = string.Empty;

    /// <summary>仓库根目录名（用作窗口标题）。</summary>
    public string Name => System.IO.Path.GetFileName(Path.TrimEnd(System.IO.Path.DirectorySeparatorChar));

    /// <summary>当前 HEAD 指向的分支名；分离 HEAD 时为 null。</summary>
    public string? HeadBranch { get; init; }

    /// <summary>HEAD 提交 SHA（短）。空仓库时为 null。</summary>
    public string? HeadSha { get; init; }

    /// <summary>HEAD 提交的简短消息。</summary>
    public string? HeadMessage { get; init; }

    /// <summary>是否为裸仓库。</summary>
    public bool IsBare { get; init; }

    /// <summary>未提交改动数量（已暂存 + 未暂存 + 未跟踪）。</summary>
    public int PendingChanges { get; init; }

    /// <summary>本地分支总数。</summary>
    public int BranchCount { get; init; }

    /// <summary>标签总数。</summary>
    public int TagCount { get; init; }

    /// <summary>远程总数。</summary>
    public int RemoteCount { get; init; }
}
