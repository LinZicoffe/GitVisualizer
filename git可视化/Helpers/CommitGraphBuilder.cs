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
/// <para>
/// 查找沿用 <see cref="List{T}.IndexOf"/>：当多个 lane 同时指向同一 sha（多条分支汇入同一提交）时，
/// IndexOf 返回第一个匹配（最小 lane），保证 lane 选择稳定可预期。lane 数等于并发分支数，
/// 实际很小（通常 &lt; 20），O(n) 查找开销可忽略；引入额外引用计数结构以换 O(1) 得不偿失。
/// </para><para>
/// 性能优化体现在单遍构建：边的收集与节点创建在主循环内同步完成，消除原实现「先建节点、再用
/// edgesBySha 字典二次遍历填充入边」的双遍分配。
/// </para>
/// </remarks>
public static class CommitGraphBuilder
{
    public static IReadOnlyList<CommitGraphNode> Build(IReadOnlyList<CommitModel> commits)
    {
        if (commits.Count == 0) return Array.Empty<CommitGraphNode>();

        var nodes = new List<CommitGraphNode>(commits.Count);
        // activeLanes[i]：该 lane 当前延伸到的父 sha（下一个将绘制在此 lane 的提交）；null 表示空闲可复用。
        var activeLanes = new List<string?>();

        foreach (var c in commits)
        {
            var inEdges = new List<LaneEdge>(c.Parents.Count);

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
                    // 跨 lane 边：父 lane → 当前提交 lane（单遍内直接收集，无需二次遍历）
                    inEdges.Add(new LaneEdge(pLane, lane));
                }
            }

            // P2-B criss-cross 修复：提交 c 落定 lane 后，清理其他仍指向 c.Sha 的活跃 lane。
            // 场景：两条分支共享同样的两个父（criss-cross / octopus）时，多个 lane 会同时
            // 指向同一 sha。IndexOf(c.Sha) 只命中第一个并复用，其余 lane 若不清理会永远残留
            // （后续 IndexOf(null) 找不到它，它也不是 null），导致死 lane 泄漏、graph 越来越宽。
            for (int k = 0; k < activeLanes.Count; k++)
                if (k != lane && activeLanes[k] == c.Sha)
                    activeLanes[k] = null;

            nodes.Add(new CommitGraphNode
            {
                Commit = c,
                Lane = lane,
                InEdges = inEdges.Count == 0 ? Array.Empty<LaneEdge>() : inEdges
            });
        }

        return nodes;
    }
}
