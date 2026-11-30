using EmoTracker.Core;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Avalonia.Data.Converters;

namespace EmoTracker.UI.Converters;

public class PackageManagerTooltipConverter : Singleton<PackageManagerTooltipConverter>, IMultiValueConverter
{
    public object Convert(IList<object> values, Type targetType, object parameter, CultureInfo culture)
    {
        var updatesAvailable = values.Count > 0 && values[0] is true;
        var currentHasUpdate = values.Count > 1 && values[1] is true;
        var anyInstalled = values.Count > 2 && values[2] is true;

        if (!anyInstalled) { return "Install your first package!"; }

        return currentHasUpdate || updatesAvailable ? "Package Updates Are Available" : "Package Manager";
    }
}

public class EnspacenCamelCaseConverter : Singleton<EnspacenCamelCaseConverter>, IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value?.ToString() is not string text) { return null; }

        try
        {
            return Regex.Replace(text, "([a-z](?=[A-Z0-9])|[A-Z](?=[A-Z][a-z]))", "$1 ");
        }
        catch { }

        return null;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
