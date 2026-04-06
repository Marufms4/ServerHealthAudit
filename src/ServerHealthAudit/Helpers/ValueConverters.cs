using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace ServerHealthAudit.Helpers;

/// <summary>
/// Converts a double percentage (0-100) to a proportional width for manual bars.
/// </summary>
[ValueConversion(typeof(double), typeof(double))]
public sealed class PercentToWidthConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is double pct && parameter is string maxStr && double.TryParse(maxStr, out var max))
            return pct / 100.0 * max;
        return 0.0;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => DependencyProperty.UnsetValue;
}

/// <summary>
/// Converts bool → Visibility (True = Visible, False = Collapsed).
/// </summary>
[ValueConversion(typeof(bool), typeof(Visibility))]
public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is true ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is Visibility.Visible;
}

/// <summary>
/// Maps a health score (0-100) to a brush colour (green / yellow / red).
/// </summary>
[ValueConversion(typeof(int), typeof(Brush))]
public sealed class HealthScoreToColorConverter : IValueConverter
{
    private static readonly SolidColorBrush Green  = new(Color.FromRgb(0xa6, 0xe3, 0xa1));
    private static readonly SolidColorBrush Yellow = new(Color.FromRgb(0xf9, 0xe2, 0xaf));
    private static readonly SolidColorBrush Red    = new(Color.FromRgb(0xf3, 0x8b, 0xa8));

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is int score)
        {
            if (score >= 75) return Green;
            if (score >= 45) return Yellow;
            return Red;
        }
        return Green;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => DependencyProperty.UnsetValue;
}

/// <summary>
/// Converts a string colour hex (e.g. "#22c55e") to a SolidColorBrush.
/// Used for dynamic bar colours from ViewModel strings.
/// </summary>
[ValueConversion(typeof(string), typeof(Brush))]
public sealed class StringToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is string hex)
        {
            try { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); }
            catch { }
        }
        return Brushes.Gray;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => DependencyProperty.UnsetValue;
}
