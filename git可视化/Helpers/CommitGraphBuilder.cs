using git可视化.Models;

namespace git可视化.Helpers;

public static class CommitGraphBuilder
{
    /// <summary>
    /// 拓扑 + Lane 分配算法。
    /// 输入：已按 (Topological, Time) 排序的提交列表（新提交在前）。
    /// 输出：为每个提交分配一个 lane（列）号，并计算父→子连接边的 fromLane/toLane。
    /// </summary>
    public static IReadOnlyList<CommitGraphNode> Build(IReadOnlyList<CommitModel> commits)
    {
        if (commits.Count == 0) return Array.Empty<CommitGraphNode>();

        var lanes = new List<string?>();  // 每个 lane 当前代表的 commit sha（null=空 lane）
        var edgesBySha = new Dictionary<string, List<LaneEdge>>(StringComparer.OrdinalIgnoreCase);
        var nodeLane = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        var nodes = new List<CommitGraphNode>(commits.Count);

        foreach (var c in commits)
        {
            // 1) 找到该提交所属的 lane（如果还没分配，则新开一列）
            int lane = FindOrAssignLane(lanes, c.Sha);

            // 2) 处理父提交：决定它们应该出现在哪一 lane
            var parentShas = c.Parents.Count == 0
                ? new[] { SentinelEnd }  // 无父：终端节点
                : c.Parents;

            // 收集本提交需要"留下"的边：父→当前
            foreach (var pSha in parentShas)
            {
                if (pSha == SentinelEnd) continue;
                int parentLane = FindOrAssignLane(lanes, pSha);
                if (parentLane != lane)
                {
                    // 父在另一个 lane 上，记录边
                    AddEdge(edgesBySha, c.Sha, parentLane, lane);
                }
            }

            // 3) 移除当前提交从 lane 占位（lane 变成"通过"状态——保持 lane 字符串但本行已绘制节点）
            //    实际处理：在下一行开始时，本 sha 仍可能被父引用作为 lane 占位
            lanes[lane] = null;

            // 4) 重新建立父在 lane 上的占位（因为父可能在后续 commit 中再次出现作为多父的合并源）
            foreach (var pSha in parentShas)
            {
                if (pSha == SentinelEnd) continue;
                if (!lanes.Contains(pSha))
                {
                    int free = lanes.IndexOf(null);
                    if (free < 0)
                    {
                        lanes.Add(pSha);
                    }
                    else
                    {
                        lanes[free] = pSha;
                    }
                }
            }

            nodeLane[c.Sha] = lane;
            nodes.Add(new CommitGraphNode { Commit = c, Lane = lane });
        }

        // 5) 给每个节点的入边（来自其父）填充
        // edgesBySha[sha] 是节点 sha 收到的所有 lane 切换边，存的是 (fromLane=父lane, toLane=子lane)
        var result = new List<CommitGraphNode>(nodes.Count);
        for (int i = 0; i < nodes.Count; i++)
        {
            var n = nodes[i];
            var inEdges = edgesBySha.TryGetValue(n.Commit.Sha, out var list) ? (IReadOnlyList<LaneEdge>)list : Array.Empty<LaneEdge>();
            result.Add(new CommitGraphNode { Commit = n.Commit, Lane = n.Lane, InEdges = inEdges });
        }
        return result;
    }

    private const string SentinelEnd = "__END__";

    private static int FindOrAssignLane(List<string?> lanes, string sha)
    {
        var idx = lanes.IndexOf(sha);
        if (idx >= 0) return idx;
        var free = lanes.IndexOf(null);
        if (free >= 0)
        {
            lanes[free] = sha;
            return free;
        }
        lanes.Add(sha);
        return lanes.Count - 1;
    }

    private static void AddEdge(Dictionary<string, List<LaneEdge>> map, string childSha, int fromLane, int toLane)
    {
        if (!map.TryGetValue(childSha, out var list))
        {
            list = new List<LaneEdge>(2);
            map[childSha] = list;
        }
        list.Add(new LaneEdge(fromLane, toLane));
    }
}
