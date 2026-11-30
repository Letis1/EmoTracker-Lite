using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace EmoTracker.UI.Converters;

public class FlagsEnumToBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        try
        {
            var valueEnum = value as Enum;
            if (valueEnum != null && parameter?.ToString() is string flagName)
            {
                var enumType = valueEnum.GetType();
                var paramValue = (Enum)Enum.Parse(enumType, flagName, true);
                if (valueEnum.HasFlag(paramValue)) { return true; }
            }
        }
        catch { }

        return false;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
