#nullable enable
using EmoTracker.Core;
using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;

namespace EmoTracker.UI.Converters;

public class NegativeToNaNDoubleConverter : Singleton<NegativeToNaNDoubleConverter>, IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not double d) { return double.NaN; }

        return d < 0 ? double.NaN : d;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

public class NegativeToZeroDoubleConverter : Singleton<NegativeToZeroDoubleConverter>, IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not double d) { return 0.0; }

        return d < 0 ? 0.0 : d;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

public class NegativeToInfinityDoubleConverter : Singleton<NegativeToInfinityDoubleConverter>, IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not double d) { return double.PositiveInfinity; }

        return d < 0 ? double.PositiveInfinity : d;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

public class NegativeToUnsetConverter : Singleton<NegativeToUnsetConverter>, IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is double d && d >= 0) { return d; }

        return parameter != null
               && double.TryParse(parameter.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture,
                   out var fallback)
            ? fallback
            : AvaloniaProperty.UnsetValue;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

public class CanvasPositionConverter : Singleton<CanvasPositionConverter>, IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not double d) { return 0.0; }

        return d <= 0 ? 0.0 : d;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

public class CanvasZIndexConverter : Singleton<CanvasZIndexConverter>, IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not double d) { return 0; }

        return d <= 0 ? 0 : (int)d;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

public class IconDimensionMultiConverter : Singleton<IconDimensionMultiConverter>, IMultiValueConverter
{
    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        var myDim = values.Count > 0 && values[0] is double d0 ? d0 : double.NaN;
        var otherDim = values.Count > 1 && values[1] is double d1 ? d1 : double.NaN;
        var isWidth = string.Equals(parameter?.ToString(), "Width", StringComparison.OrdinalIgnoreCase);
        var bitmap = values.Count > 2 ? values[2] as Bitmap : null;

        if (!double.IsNaN(myDim) && myDim >= 0) { return myDim; }

        if (otherDim > 0 && !double.IsNaN(otherDim) && bitmap != null)
        {
            double pixW = bitmap.PixelSize.Width;
            double pixH = bitmap.PixelSize.Height;
            if (pixW > 0 && pixH > 0)
            {
                return isWidth ? otherDim * pixW / pixH : otherDim * pixH / pixW;
            }
        }

        if (bitmap == null) { return 32.0; }

        return isWidth ? (double)bitmap.PixelSize.Width : (double)bitmap.PixelSize.Height;
    }
}
