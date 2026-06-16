namespace GitVisualizer.Models;

/// <summary>
/// 提交图节点：在 CommitModel 基础上附加 lane 几何信息，
/// 供 CommitGraphControl 绘制节点与曲线。
/// </summary>
public sealed class CommitGraphNode
{
    public CommitModel Commit { get; init; } = null!;

    /// <summary>该提交所在的 lane（列）号。</summary>
    public int Lane { get; init; }

    /// <summary>
    /// 该提交在屏幕上需要绘制的入边（来自父节点）的 lane 轨迹集合。
    /// 每个元素是一组 lane 索引序列，供贝塞尔曲线绘制使用。
    /// </summary>
    public IReadOnlyList<LaneEdge> InEdges { get; init; } = Array.Empty<LaneEdge>();
}

/// <summary>一条连接父→子提交的边。</summary>
public readonly struct LaneEdge
{
    public LaneEdge(int fromLane, int toLane)
    {
        FromLane = fromLane;
        ToLane = toLane;
    }

    /// <summary>父节点 lane（上方）。</summary>
    public int FromLane { get; }

    /// <summary>子节点 lane（下方）。</summary>
    public int ToLane { get; }

    /// <summary>是否产生 lane 切换（合并/分叉时）。</summary>
    public bool IsLaneChange => FromLane != ToLane;
}
