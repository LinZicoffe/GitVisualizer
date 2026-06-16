using GitVisualizer.Helpers;
using GitVisualizer.Models;
using Xunit;

namespace GitVisualizer.Tests;

/// <summary>
/// CommitGraphBuilder lane 分配算法的单元测试。
/// 覆盖线性历史、合并、根提交、空输入、跨 lane 边等关键场景。
/// </summary>
public class CommitGraphBuilderTests
{
    private static CommitModel Commit(string sha, params string[] parents) => new()
    {
        Sha = sha,
        Parents = parents
    };

    private static int LaneOf(IReadOnlyList<CommitGraphNode> nodes, string sha) =>
        nodes.First(n => n.Commit.Sha == sha).Lane;

    private static CommitGraphNode NodeOf(IReadOnlyList<CommitGraphNode> nodes, string sha) =>
        nodes.First(n => n.Commit.Sha == sha);

    [Fact]
    public void EmptyInput_ReturnsEmpty()
    {
        var graph = CommitGraphBuilder.Build(Array.Empty<CommitModel>());
        Assert.Empty(graph);
    }

    [Fact]
    public void LinearHistory_StaysInLaneZero()
    {
        // c3 ← c2 ← c1（c3 最新）。线性历史应全部在 lane 0，不左右摆动。
        var commits = new[]
        {
            Commit("c3", "c2"),
            Commit("c2", "c1"),
            Commit("c1")
        };

        var graph = CommitGraphBuilder.Build(commits);

        Assert.Equal(0, LaneOf(graph, "c3"));
        Assert.Equal(0, LaneOf(graph, "c2"));
        Assert.Equal(0, LaneOf(graph, "c1"));
    }

    [Fact]
    public void RootCommit_HasNoEdges()
    {
        var graph = CommitGraphBuilder.Build(new[] { Commit("root") });

        Assert.Single(graph);
        Assert.Equal(0, graph[0].Lane);
        Assert.Empty(graph[0].InEdges);
    }

    [Fact]
    public void SimpleMerge_FirstParentStaysInLane_SecondParentBranches()
    {
        //        c4(merge, 第一父=c3)
        //       /                  \
        //      c3                   c2
        //       \                  /
        //              c1(root)
        var commits = new[]
        {
            Commit("c4", "c3", "c2"),
            Commit("c3", "c1"),
            Commit("c2", "c1"),
            Commit("c1")
        };

        var graph = CommitGraphBuilder.Build(commits);

        // 第一父分支 c4→c3→c1 保持 lane 0；第二父 c2 走 lane 1
        Assert.Equal(0, LaneOf(graph, "c4"));
        Assert.Equal(0, LaneOf(graph, "c3"));
        Assert.Equal(1, LaneOf(graph, "c2"));
        Assert.Equal(0, LaneOf(graph, "c1"));
    }

    [Fact]
    public void SimpleMerge_RecordsLaneChangeEdgeForSecondParent()
    {
        var commits = new[]
        {
            Commit("m", "a", "b"),
            Commit("a", "r"),
            Commit("b", "r"),
            Commit("r")
        };

        var graph = CommitGraphBuilder.Build(commits);

        // 合并提交 m 应有一条来自第二父（lane 1）→ lane 0 的跨 lane 边
        var mergeNode = NodeOf(graph, "m");
        Assert.Contains(mergeNode.InEdges, e => e.FromLane == 1 && e.ToLane == 0);
        // 直连第一父（同 lane）不应产生跨 lane 边
        Assert.DoesNotContain(mergeNode.InEdges, e => e.FromLane == 0);
    }

    [Fact]
    public void TwoParallelBranches_UseDistinctLanes()
    {
        // 两条独立分支线最终汇入 root：b 线与 a 线应占不同 lane
        var commits = new[]
        {
            Commit("head", "b1", "a1"),
            Commit("b1", "root"),
            Commit("a1", "root"),
            Commit("root")
        };

        var graph = CommitGraphBuilder.Build(commits);

        // head 与第一父 b1 同 lane；a1 在另一 lane；root 回到第一父 lane
        int headLane = LaneOf(graph, "head");
        Assert.Equal(headLane, LaneOf(graph, "b1"));
        Assert.NotEqual(headLane, LaneOf(graph, "a1"));
        Assert.Equal(headLane, LaneOf(graph, "root"));
    }

    [Fact]
    public void OctopusMerge_AllExtraParentsGetDistinctLanes()
    {
        // 三方合并：m 的三个父 a/b/c，b、c 各开新 lane
        var commits = new[]
        {
            Commit("m", "a", "b", "c"),
            Commit("a", "r"),
            Commit("b", "r"),
            Commit("c", "r"),
            Commit("r")
        };

        var graph = CommitGraphBuilder.Build(commits);

        var lanes = new[] { LaneOf(graph, "a"), LaneOf(graph, "b"), LaneOf(graph, "c") };
        Assert.Equal(3, lanes.Distinct().Count()); // 三个父各占独立 lane
        Assert.Equal(LaneOf(graph, "m"), LaneOf(graph, "a")); // 第一父与 m 同 lane
    }
}
