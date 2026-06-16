using GitVisualizer.Models;

namespace GitVisualizer.Helpers;

/// <summary>
/// 拓扑 + Lane 分配算法。
/// 输入：已按 (Topological, Time) 排序的提交列表（新提交在前）。
/// 输出：为每个提交分配 lane（列）号，并记录跨 lane 的父子边（供控件量算宽度）。
/// </summary>
/// <remarks>
/// 算法：维护一组活跃 lane，每个 lane 记录其“当前延伸到的父 sha”。
///   - 提交出现在其所属 lane：若它已是某 lane 的延伸目标则沿用，否则占用空闲/新 lane；
///   - 第一父继承该 lane（直线延伸），其余父各自占用新的空闲 lane（分支线），并记录跨 lane 边；
///   - 无父提交（root）回收其 lane。
/// 这样线性历史始终在同一 lane，仅在分叉/合并处开新 lane。
/// </remarks>
public static class CommitGraphBuilder
{
    public static IReadOnlyList<CommitGraphNode> Build(IReadOnlyList<CommitModel> commits)
    {
        if (commits.Count == 0) return Array.Empty<CommitGraphNode>();

        var nodes = new List<CommitGraphNode>(commits.Count);
        var edgesBySha = new Dictionary<string, List<LaneEdge>>(StringComparer.Ordinal);
        // activeLanes[i]：该 lane 当前延伸到的父 sha（下一个将绘制在此 lane 的提交）；null 表示空闲可复用。
        var activeLanes = new List<string?>();

        foreach (var c in commits)
        {
            // 1) 定位提交所在 lane：若已是某 lane 的延伸目标则沿用，否则占用空闲/新 lane。
            int lane = activeLanes.IndexOf(c.Sha);
            if (lane < 0)
            {
                lane = activeLanes.IndexOf(null);
                if (lane < 0)
                {
                    activeLanes.Add(null);
                    lane = activeLanes.Count - 1;
                }
            }

            // 2) 处理父：第一父继承当前 lane；其余父占用新 lane 并记录跨 lane 边。
            if (c.Parents.Count == 0)
            {
                activeLanes[lane] = null; // 终端节点，回收 lane
            }
            else
            {
                activeLanes[lane] = c.Parents[0]; // 第一父：直线延伸
                for (int i = 1; i < c.Parents.Count; i++)
                {
                    var pSha = c.Parents[i];
                    int pLane = activeLanes.IndexOf(pSha);
                    if (pLane < 0)
                    {
                        pLane = activeLanes.IndexOf(null);
                        if (pLane < 0)
                        {
                            activeLanes.Add(pSha);
                            pLane = activeLanes.Count - 1;
                        }
                        else
                        {
                            activeLanes[pLane] = pSha;
                        }
                    }
                    // 跨 lane 边：父 lane → 当前提交 lane
                    AddEdge(edgesBySha, c.Sha, pLane, lane);
                }
            }

            nodes.Add(new CommitGraphNode { Commit = c, Lane = lane });
        }

        // 3) 填充每个节点的入边集合。
        var result = new List<CommitGraphNode>(nodes.Count);
        foreach (var n in nodes)
        {
            var inEdges = edgesBySha.TryGetValue(n.Commit.Sha, out var list)
                ? (IReadOnlyList<LaneEdge>)list
                : Array.Empty<LaneEdge>();
            result.Add(new CommitGraphNode { Commit = n.Commit, Lane = n.Lane, InEdges = inEdges });
        }
        return result;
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
