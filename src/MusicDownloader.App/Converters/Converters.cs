using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using MusicDownloader.Core.Models;

namespace MusicDownloader.App.Converters;

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var flag = value is bool b && b;
        if (Invert)
            flag = !flag;
        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is Visibility v && (Invert ? v != Visibility.Visible : v == Visibility.Visible);
}

public sealed class InverseBooleanConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is bool b ? !b : true;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is bool b ? !b : false;
}

public sealed class StringNotEmptyToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is string s && !string.IsNullOrWhiteSpace(s) ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Binding.DoNothing;
}

public sealed class StatusToBrushConverter : IValueConverter
{
    private static SolidColorBrush Brush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    private static readonly Brush Success = Brush("#34D399");
    private static readonly Brush Danger = Brush("#FF6B6B");
    private static readonly Brush Warning = Brush("#FBBF24");
    private static readonly Brush Accent = Brush("#FF5C7E");
    private static readonly Brush Muted = Brush("#8A94A8");
    private static readonly Brush Neutral = Brush("#A3ADC2");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is JobStatus status)
        {
            return status switch
            {
                JobStatus.Completed => Success,
                JobStatus.Failed => Danger,
                JobStatus.Skipped => Warning,
                JobStatus.Downloading or JobStatus.Converting => Accent,
                JobStatus.Canceled => Muted,
                _ => Neutral,
            };
        }
        if (value is string text)
        {
            return text switch
            {
                "Completed" => Success,
                "Failed" => Danger,
                "Skipped" => Warning,
                "Canceled" => Muted,
                _ => Neutral,
            };
        }
        return Neutral;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Binding.DoNothing;
}
