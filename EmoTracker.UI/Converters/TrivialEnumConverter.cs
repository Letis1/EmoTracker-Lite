using EmoTracker.Core;
using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace EmoTracker.UI.Converters;

public class TrivialEnumConverter : Singleton<TrivialEnumConverter>, IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value?.ToString() is not string name) { return null; }

        try
        {
            return Enum.Parse(targetType, name);
        }
        catch { }

        return null;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
