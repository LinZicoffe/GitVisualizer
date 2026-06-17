using System.Globalization;
using System.Windows.Data;
using System.Windows.Markup;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using System.Windows.Media;
using GitVisualizer.Models;

namespace GitVisualizer.Helpers;

/// <summary>辅助：构造 SolidColorBrush 并立即 Freeze，避免跨线程访问异常并降低渲染开销。</summary>
internal static class BrushFactory
{
    public static Brush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
    public static Brush Frozen(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}

[ValueConversion(typeof(ChangeKind), typeof(Brush))]
public sealed class ChangeKindToBrushConverter : IValueConverter
{
    private static readonly Brush Added = BrushFactory.Frozen(80, 200, 120);
    private static readonly Brush Deleted = BrushFactory.Frozen(248, 81, 73);
    private static readonly Brush Modified = BrushFactory.Frozen(255, 184, 0);
    private static readonly Brush Renamed = BrushFactory.Frozen(76, 156, 214);
    private static readonly Brush Conflict = BrushFactory.Frozen(233, 80, 168);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is ChangeKind k) return k switch
        {
            ChangeKind.Added => Added,
            ChangeKind.Deleted => Deleted,
            ChangeKind.Modified => Modified,
            ChangeKind.Renamed => Renamed,
            ChangeKind.Copied => Renamed,
            ChangeKind.Conflicted => Conflict,
            ChangeKind.TypeChanged => Modified,
            _ => Brushes.Gray
        };
        if (value is FileChangeGroup g) return g switch
        {
            FileChangeGroup.StagedAdded or FileChangeGroup.Untracked => Added,
            FileChangeGroup.StagedDeleted or FileChangeGroup.Missing => Deleted,
            FileChangeGroup.StagedModified or FileChangeGroup.Modified => Modified,
            FileChangeGroup.StagedRenamed or FileChangeGroup.RenamedInWorkDir => Renamed,
            FileChangeGroup.Conflicted => Conflict,
            _ => Brushes.Gray
        };
        return Brushes.Gray;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

[ValueConversion(typeof(ChangeKind), typeof(string))]
public sealed class ChangeKindToGlyphConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is ChangeKind k) return k switch
        {
            ChangeKind.Added => "A",
            ChangeKind.Deleted => "D",
            ChangeKind.Modified => "M",
            ChangeKind.Renamed => "R",
            ChangeKind.Copied => "C",
            ChangeKind.Conflicted => "U",
            ChangeKind.TypeChanged => "T",
            _ => " "
        };
        if (value is FileChangeGroup g) return g switch
        {
            FileChangeGroup.StagedAdded or FileChangeGroup.Untracked => "A",
            FileChangeGroup.StagedDeleted or FileChangeGroup.Missing => "D",
            FileChangeGroup.StagedModified or FileChangeGroup.Modified => "M",
            FileChangeGroup.StagedRenamed or FileChangeGroup.RenamedInWorkDir => "R",
            FileChangeGroup.Conflicted => "U",
            _ => "?"
        };
        return "?";
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

public static class LaneBrushes
{
    // 预 Freeze 的笔刷避免跨线程 / 性能问题
    public static Brush Pick(int lane) => Palette[lane % Palette.Length];

    public static readonly Brush[] Palette =
    {
        new SolidColorBrush(System.Windows.Media.Color.FromRgb(0, 120, 215)),
        new SolidColorBrush(System.Windows.Media.Color.FromRgb(233, 80, 168)),
        new SolidColorBrush(System.Windows.Media.Color.FromRgb(0, 153, 76)),
        new SolidColorBrush(System.Windows.Media.Color.FromRgb(248, 124, 24)),
        new SolidColorBrush(System.Windows.Media.Color.FromRgb(154, 102, 220)),
        new SolidColorBrush(System.Windows.Media.Color.FromRgb(0, 188, 212)),
        new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 193, 7)),
        new SolidColorBrush(System.Windows.Media.Color.FromRgb(220, 80, 80))
    };

    static LaneBrushes()
    {
        foreach (var b in Palette)
            if (b.CanFreeze) b.Freeze();
    }
}

[ValueConversion(typeof(DiffLineType), typeof(Brush))]
public sealed class DiffLineTypeToBrushConverter : IValueConverter
{
    private static readonly Brush Added = BrushFactory.Frozen(80, 80, 200, 120);
    private static readonly Brush Deleted = BrushFactory.Frozen(80, 248, 81, 73);
    private static readonly Brush Hunk = BrushFactory.Frozen(60, 70, 90);
    private static readonly Brush Header = BrushFactory.Frozen(45, 50, 65);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is DiffLineType t ? t switch
        {
            DiffLineType.Added => Added,
            DiffLineType.Deleted => Deleted,
            DiffLineType.HunkHeader => Hunk,
            DiffLineType.FileHeader => Header,
            _ => Brushes.Transparent
        } : Brushes.Transparent;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

[ValueConversion(typeof(DiffLineType), typeof(Brush))]
public sealed class DiffLineTypeToForegroundConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is DiffLineType t ? t switch
        {
            DiffLineType.Added => Brushes.LightGreen,
            DiffLineType.Deleted => Brushes.OrangeRed,
            DiffLineType.HunkHeader => Brushes.CornflowerBlue,
            _ => Brushes.White
        } : Brushes.White;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

[ValueConversion(typeof(bool), typeof(System.Windows.Visibility))]
public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        bool visible = value is bool b && b;
        if (parameter is string s && s.Equals("Invert", StringComparison.OrdinalIgnoreCase))
            visible = !visible;
        return visible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

[ValueConversion(typeof(bool), typeof(bool))]
public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is bool b ? !b : false;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is bool b ? !b : false;
}

[ValueConversion(typeof(object), typeof(System.Windows.Visibility))]
public sealed class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is null ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

[ValueConversion(typeof(bool), typeof(Brush))]
public sealed class BoolToBrushConverter : IValueConverter
{
    private static readonly Brush Accent = BrushFactory.Frozen(0, 120, 215);
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is bool b && b ? Accent : Brushes.Transparent;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

[ValueConversion(typeof(bool), typeof(System.Windows.FontWeight))]
public sealed class BoolToFontWeightConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is bool b && b ? System.Windows.FontWeights.Bold : System.Windows.FontWeights.Normal;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}
