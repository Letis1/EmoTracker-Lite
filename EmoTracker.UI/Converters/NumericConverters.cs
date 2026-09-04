#nullable enable annotations
using EmoTracker.Core;
using System;
using System.Collections.Generic;
using System.Globalization;

using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;

namespace EmoTracker.UI.Converters
{
    public class NegativeToNaNDoubleConverter : Singleton<NegativeToNaNDoubleConverter>, IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is double d) return d < 0 ? double.NaN : d;
            return double.NaN;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    public class NegativeToZeroDoubleConverter : Singleton<NegativeToZeroDoubleConverter>, IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is double d) return d < 0 ? 0.0 : d;
            return 0.0;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    public class NegativeToInfinityDoubleConverter : Singleton<NegativeToInfinityDoubleConverter>, IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is double d) return d < 0 ? double.PositiveInfinity : d;
            return double.PositiveInfinity;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    public class NegativeToUnsetConverter : Singleton<NegativeToUnsetConverter>, IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is double d && d >= 0) return d;
            if (parameter != null
                && double.TryParse(parameter.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double fallback))
                return fallback;
            return AvaloniaProperty.UnsetValue;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    public class CanvasPositionConverter : Singleton<CanvasPositionConverter>, IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is double d) return d <= 0 ? 0.0 : d;
            return 0.0;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    public class CanvasZIndexConverter : Singleton<CanvasZIndexConverter>, IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is double d) return d <= 0 ? 0 : (int)d;
            return 0;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    public class IconDimensionMultiConverter : Singleton<IconDimensionMultiConverter>, IMultiValueConverter
    {
        public object Convert(IList<object> values, Type targetType, object parameter, CultureInfo culture)
        {
            double myDim    = values.Count > 0 && values[0] is double d0 ? d0 : double.NaN;
            double otherDim = values.Count > 1 && values[1] is double d1 ? d1 : double.NaN;
            bool isWidth = string.Equals(parameter?.ToString(), "Width", StringComparison.OrdinalIgnoreCase);
            Bitmap bitmap = values.Count > 2 ? values[2] as Bitmap : null;

            if (!double.IsNaN(myDim) && myDim >= 0)
                return myDim;

            if (otherDim > 0 && !double.IsNaN(otherDim) && bitmap != null)
            {
                double pixW = bitmap.PixelSize.Width;
                double pixH = bitmap.PixelSize.Height;
                if (pixW > 0 && pixH > 0)
                    return isWidth ? otherDim * pixW / pixH : otherDim * pixH / pixW;
            }

            if (bitmap != null)
                return isWidth ? (double)bitmap.PixelSize.Width : (double)bitmap.PixelSize.Height;

            return 32.0;
        }
    }
}
