using System.Windows;
using System.Windows.Media;
using Size = System.Windows.Size;
using GitVisualizer.Helpers;
using GitVisualizer.Models;

namespace GitVisualizer.Controls;

public class CommitGraphControl : FrameworkElement
{
    public static readonly DependencyProperty NodesProperty = DependencyProperty.Register(
        nameof(Nodes),
        typeof(IReadOnlyList<CommitGraphNode>),
        typeof(CommitGraphControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, OnNodesChanged));

    public IReadOnlyList<CommitGraphNode>? Nodes
    {
        get => (IReadOnlyList<CommitGraphNode>?)GetValue(NodesProperty);
        set => SetValue(NodesProperty, value);
    }

    public static readonly DependencyProperty VerticalOffsetProperty = DependencyProperty.Register(
        nameof(VerticalOffset),
        typeof(double),
        typeof(CommitGraphControl),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

    public double VerticalOffset
    {
        get => (double)GetValue(VerticalOffsetProperty);
        set => SetValue(VerticalOffsetProperty, value);
    }

    public double RowHeight { get; set; } = 26;
    public double LaneWidth { get; set; } = 22;
    public double NodeRadius { get; set; } = 6;
    public double LineThickness { get; set; } = 2;

    private Dictionary<string, (int index, int lane)> _lookup = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, Pen> _penCache = new();
    private static readonly Pen _nodeOutlinePen = CreateFrozenPen(Brushes.White, 1.2);

    private static void OnNodesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is CommitGraphControl c) c.RebuildLookup();
    }

    private void RebuildLookup()
    {
        _lookup.Clear();
        if (Nodes is null) return;
        for (int i = 0; i < Nodes.Count; i++)
        {
            var n = Nodes[i];
            _lookup[n.Commit.Sha] = (i, n.Lane);
        }
    }

    // 按 lane 缓存 Pen：LaneBrushes.Pick(lane) 是确定性映射，同一 lane 颜色不变，
    // 滚动重绘时无需每帧 new+Freeze。
    private Pen GetLanePen(int lane)
    {
        if (!_penCache.TryGetValue(lane, out var pen))
        {
            pen = new Pen(LaneBrushes.Pick(lane), LineThickness)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            pen.Freeze();
            _penCache[lane] = pen;
        }
        return pen;
    }

    private static Pen CreateFrozenPen(Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness);
        pen.Freeze();
        return pen;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Nodes is null || Nodes.Count == 0) return new Size(0, 0);
        int maxLane = 0;
        foreach (var n in Nodes)
        {
            maxLane = Math.Max(maxLane, n.Lane);
            foreach (var e in n.InEdges)
                maxLane = Math.Max(maxLane, Math.Max(e.FromLane, e.ToLane));
        }
        double width = (maxLane + 1) * LaneWidth + NodeRadius * 2;
        double height = Nodes.Count * RowHeight;
        return new Size(width, height);
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (Nodes is null || Nodes.Count == 0) return;

        var offset = -VerticalOffset;

        int visibleStart = Math.Max(0, (int)(VerticalOffset / RowHeight) - 1);
        int visibleEnd = Math.Min(Nodes.Count, (int)((VerticalOffset + RenderSize.Height) / RowHeight) + 2);

        for (int i = visibleStart; i < visibleEnd; i++)
        {
            var node = Nodes[i];
            var cy = (i + 0.5) * RowHeight + offset;
            var cx = (node.Lane + 0.5) * LaneWidth;
            var brush = LaneBrushes.Pick(node.Lane);

            foreach (var pSha in node.Commit.Parents)
            {
                if (!_lookup.TryGetValue(pSha, out var info)) continue;
                var pIndex = info.index;
                if (pIndex < visibleStart - 5 || pIndex > visibleEnd + 5) continue;

                var py = (pIndex + 0.5) * RowHeight + offset;
                var px = (info.lane + 0.5) * LaneWidth;

                var pen = GetLanePen(info.lane);

                if (Math.Abs(info.lane - node.Lane) < 0.5)
                {
                    dc.DrawLine(pen, new Point(px, py), new Point(cx, cy));
                }
                else
                {
                    var geo = new StreamGeometry();
                    using (var ctx = geo.Open())
                    {
                        var midY = (py + cy) / 2;
                        ctx.BeginFigure(new Point(px, py), false, false);
                        ctx.BezierTo(
                            new Point(px, midY),
                            new Point(cx, midY),
                            new Point(cx, cy),
                            true, false);
                    }
                    geo.Freeze();
                    dc.DrawGeometry(null, pen, geo);
                }
            }
        }

        for (int i = visibleStart; i < visibleEnd; i++)
        {
            var node = Nodes[i];
            var cy = (i + 0.5) * RowHeight + offset;
            var cx = (node.Lane + 0.5) * LaneWidth;
            var brush = LaneBrushes.Pick(node.Lane);
            var isHead = node.Commit.Refs.Any(r => r.StartsWith("HEAD", StringComparison.OrdinalIgnoreCase));

            if (isHead)
                dc.DrawEllipse(Brushes.White, null, new Point(cx, cy), NodeRadius + 2.5, NodeRadius + 2.5);

            dc.DrawEllipse(brush, _nodeOutlinePen, new Point(cx, cy), NodeRadius, NodeRadius);
        }
    }
}
