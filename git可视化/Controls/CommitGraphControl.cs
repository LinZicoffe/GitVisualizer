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

    /// <summary>
    /// 跨 lane 贝塞尔几何缓存。贝塞尔形状仅由 (fromLane, toLane, rowDelta) 决定——
    /// px/cx 取决于 lane（固定），垂直跨度取决于 rowDelta（固定），与滚动 offset 无关。
    /// 故以 py=0 为基准构建归一化几何并冻结，渲染时用 TranslateTransform 平移到实际 py，
    /// 避免滚动时每帧为每条边 new StreamGeometry + 构建 + Freeze。
    /// </summary>
    private readonly Dictionary<(int FromLane, int ToLane, int RowDelta), Geometry> _bezierCache = new();

    private static readonly Pen _nodeOutlinePen = CreateFrozenPen(Brushes.White, 1.2);

    private static void OnNodesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is CommitGraphControl c) c.RebuildLookup();
    }

    private void RebuildLookup()
    {
        _lookup.Clear();
        _bezierCache.Clear(); // 节点集变化时连缓存一并失效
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

            foreach (var pSha in node.Commit.Parents)
            {
                if (!_lookup.TryGetValue(pSha, out var info)) continue;

                // P1-A：边裁剪改用「边的垂直跨度与视口」几何相交判断，
                // 替代原先「父节点索引是否在视口 ±5 行」的启发式。
                // 旧启发式在长跨距合并（父节点远在视口上方）时会整条边跳过，
                // 导致可见节点带悬空的未绘制入边。新判断只要边的任一段穿过视口即绘制。
                var pIndex = info.index;
                var py = (pIndex + 0.5) * RowHeight + offset;
                var edgeTop = Math.Min(py, cy);
                var edgeBottom = Math.Max(py, cy);
                // 视口世界坐标范围（VerticalOffset 是 ListBox 滚动偏移）
                var viewportTop = VerticalOffset;
                var viewportBottom = VerticalOffset + RenderSize.Height;
                // 边与视口无交集则跳过（±2 行余量容纳贝塞尔控制点的轻微溢出）
                if (edgeBottom < viewportTop - RowHeight * 2 || edgeTop > viewportBottom + RowHeight * 2)
                    continue;

                var px = (info.lane + 0.5) * LaneWidth;

                var pen = GetLanePen(info.lane);

                if (Math.Abs(info.lane - node.Lane) < 0.5)
                {
                    dc.DrawLine(pen, new Point(px, py), new Point(cx, cy));
                }
                else
                {
                    // 跨 lane：用按形状缓存的归一化贝塞尔 + TranslateTransform 定位到 py。
                    var geo = GetBezier(info.lane, node.Lane, i - pIndex);
                    dc.PushTransform(new TranslateTransform(0, py));
                    dc.DrawGeometry(null, pen, geo);
                    dc.Pop();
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

    /// <summary>
    /// 取（或创建并冻结）由 (fromLane, toLane, rowDelta) 唯一确定的归一化贝塞尔几何。
    /// 几何以 py=0 为基准：起点 (px,0)，终点 (cx, rowDelta*RowHeight)。
    /// </summary>
    private Geometry GetBezier(int fromLane, int toLane, int rowDelta)
    {
        var key = (fromLane, toLane, rowDelta);
        if (!_bezierCache.TryGetValue(key, out var geo))
        {
            double pxf = (fromLane + 0.5) * LaneWidth;
            double cxf = (toLane + 0.5) * LaneWidth;
            double dyf = rowDelta * RowHeight;
            double midY = dyf / 2;

            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(pxf, 0), false, false);
                ctx.BezierTo(new Point(pxf, midY), new Point(cxf, midY), new Point(cxf, dyf), true, false);
            }
            g.Freeze();
            _bezierCache[key] = g;
            geo = g;
        }
        return geo;
    }
}
