namespace GitVisualizer.Models;

/// <summary>工作区/暂存区改动条目。对应 git status 输出中的一行。</summary>
public sealed class FileChangeModel
{
    /// <summary>相对仓库根的路径。</summary>
    public string Path { get; init; } = string.Empty;

    /// <summary>展示文件名部分。</summary>
    public string FileName => System.IO.Path.GetFileName(Path);

    /// <summary>展示目录部分。</summary>
    public string Directory => System.IO.Path.GetDirectoryName(Path) ?? string.Empty;

    /// <summary>文件原始路径（仅 Rename 时有意义）。</summary>
    public string? OldPath { get; init; }

    /// <summary>该文件当前所处的分组（未跟踪/已修改/已暂存/已删除/已重命名/冲突）。</summary>
    public FileChangeGroup Group { get; init; }

    /// <summary>状态简码（M / A / D / R / ? 等）。</summary>
    public string StatusCode { get; init; } = " ";

    /// <summary>是否二进制文件（影响 diff 显示）。</summary>
    public bool IsBinary { get; init; }

    public override string ToString() => $"[{StatusCode}] {Path}";
}

/// <summary>分组用枚举：决定 UI 上列表放在哪个区。</summary>
public enum FileChangeGroup
{
    /// <summary>新增（已暂存）。</summary>
    StagedAdded,

    /// <summary>修改（已暂存）。</summary>
    StagedModified,

    /// <summary>删除（已暂存）。</summary>
    StagedDeleted,

    /// <summary>重命名（已暂存）。</summary>
    StagedRenamed,

    /// <summary>未跟踪（git 还不认识）。</summary>
    Untracked,

    /// <summary>已修改（未暂存）。</summary>
    Modified,

    /// <summary>已删除（未暂存）。</summary>
    Missing,

    /// <summary>未暂存的重命名。</summary>
    RenamedInWorkDir,

    /// <summary>忽略文件。</summary>
    Ignored,

    /// <summary>冲突文件。</summary>
    Conflicted
}
