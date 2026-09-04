using EmoTracker.Core;
using System;
using System.Globalization;

using Avalonia;
using Avalonia.Data.Converters;

namespace EmoTracker.UI.Converters
{
    public class ThicknessConverter : Singleton<ThicknessConverter>, IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            try
            {
                Data.Media.Thickness thickness = (Data.Media.Thickness)value;
                return new Thickness(thickness.Left, thickness.Top, thickness.Right, thickness.Bottom);
            }
            catch { }

            return null;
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
            double d = value is double dv ? dv : 0.0;
            return new Thickness(d);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    public class StringToThicknessConverter : Singleton<StringToThicknessConverter>, IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string s && !string.IsNullOrWhiteSpace(s))
            {
                try { return Thickness.Parse(s); }
                catch { }
            }
            return new Thickness(0);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }
}
