using System.Globalization;
using System.Windows.Data;

namespace GitVisualizer.Helpers;

public static class Humanizer
{
    public static string RelativeTime(DateTimeOffset time)
    {
        var delta = DateTimeOffset.UtcNow - time;
        var abs = delta.Duration();
        return abs switch
        {
            _ when abs < TimeSpan.FromMinutes(1) => "刚刚",
            _ when abs < TimeSpan.FromHours(1) => $"{(int)abs.TotalMinutes} 分钟前",
            _ when abs < TimeSpan.FromDays(1) => $"{(int)abs.TotalHours} 小时前",
            _ when abs < TimeSpan.FromDays(30) => $"{(int)abs.TotalDays} 天前",
            _ when abs < TimeSpan.FromDays(365) => $"{(int)(abs.TotalDays / 30)} 个月前",
            _ => $"{(int)(abs.TotalDays / 365)} 年前"
        };
    }

    public static string ShortSha(string sha) => sha.Length >= 7 ? sha[..7] : sha;
}

public sealed class RelativeTimeConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is DateTimeOffset dto) return Humanizer.RelativeTime(dto);
        if (value is DateTime dt) return Humanizer.RelativeTime(new DateTimeOffset(dt));
        return string.Empty;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

public sealed class ShortShaConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is string s ? Humanizer.ShortSha(s) : string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}
