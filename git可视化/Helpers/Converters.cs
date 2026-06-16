using System.Globalization;
using System.Windows.Data;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using System.Windows.Media;
using GitVisualizer.Models;

namespace GitVisualizer.Helpers;

public sealed class ChangeKindToBrushConverter : IValueConverter
{
    private static readonly Brush Added = new SolidColorBrush(System.Windows.Media.Color.FromRgb(80, 200, 120));
    private static readonly Brush Deleted = new SolidColorBrush(System.Windows.Media.Color.FromRgb(248, 81, 73));
    private static readonly Brush Modified = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 184, 0));
    private static readonly Brush Renamed = new SolidColorBrush(System.Windows.Media.Color.FromRgb(76, 156, 214));
    private static readonly Brush Conflict = new SolidColorBrush(System.Windows.Media.Color.FromRgb(233, 80, 168));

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

public sealed class DiffLineTypeToBrushConverter : IValueConverter
{
    private static readonly Brush Added = new SolidColorBrush(System.Windows.Media.Color.FromArgb(80, 80, 200, 120));
    private static readonly Brush Deleted = new SolidColorBrush(System.Windows.Media.Color.FromArgb(80, 248, 81, 73));
    private static readonly Brush Hunk = new SolidColorBrush(System.Windows.Media.Color.FromRgb(60, 70, 90));
    private static readonly Brush Header = new SolidColorBrush(System.Windows.Media.Color.FromRgb(45, 50, 65));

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

public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is bool b ? !b : false;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is bool b ? !b : false;
}

public sealed class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is null ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

public sealed class BoolToBrushConverter : IValueConverter
{
    private static readonly Brush Accent = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0, 120, 215));
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is bool b && b ? Accent : Brushes.Transparent;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

public sealed class BoolToFontWeightConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is bool b && b ? System.Windows.FontWeights.Bold : System.Windows.FontWeights.Normal;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}
