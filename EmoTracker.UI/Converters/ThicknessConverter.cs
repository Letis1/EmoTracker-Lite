using EmoTracker.Core;
using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Thickness = EmoTracker.Data.Media.Thickness;

namespace EmoTracker.UI.Converters;

public class ThicknessConverter : Singleton<ThicknessConverter>, IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is not Thickness thickness
            ? null
            : new Avalonia.Thickness(thickness.Left, thickness.Top, thickness.Right, thickness.Bottom);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class DoubleToThicknessConverter : Singleton<DoubleToThicknessConverter>, IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var d = value is double dv ? dv : 0.0;
        return new Avalonia.Thickness(d);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

public class StringToThicknessConverter : Singleton<StringToThicknessConverter>, IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is string s && !string.IsNullOrWhiteSpace(s))
        {
            try { return Avalonia.Thickness.Parse(s); }
            catch { }
        }

        return new Avalonia.Thickness(0);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
