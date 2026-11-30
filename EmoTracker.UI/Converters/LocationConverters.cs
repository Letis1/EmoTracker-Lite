#nullable enable
using EmoTracker.Core;
using EmoTracker.Data.Locations;
using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Data.Converters;

namespace EmoTracker.UI.Converters;

public class MapLocationVisibilityConverter : Singleton<MapLocationVisibilityConverter>, IMultiValueConverter
{
    public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Count < 9) { return true; }

        var forceVisible = values[0] is true;
        var forceInvisible = values[1] is true;
        var hasVisibleSections = values[2] is true;
        var isCleared = values[3] is AccessibilityLevel level
                        && level == AccessibilityLevel.Cleared;
        var hasAvailableItems = values[4] is true;
        var badgeCount = values[5] is int bc ? bc : 0;
        var notesEmpty = values[6] is not false;
        var displayAll = values[7] is true;
        var shiftPressed = values[8] is true;

        if (forceInvisible) { return false; }

        if (forceVisible) { return true; }

        if (!hasVisibleSections) { return false; }

        if (isCleared && !displayAll && !shiftPressed) { return false; }

        return hasAvailableItems || badgeCount != 0 || !notesEmpty || displayAll || shiftPressed;
    }
}

public class ChestAccessibleConverter : Singleton<ChestAccessibleConverter>, IMultiValueConverter
{
    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Count < 3) { return true; }

        var isNone = values[0] is AccessibilityLevel level && level == AccessibilityLevel.None;
        var alwaysAllowSection = values[1] is true;
        var alwaysAllowGlobal = values[2] is true;
        return !(isNone && !alwaysAllowSection && !alwaysAllowGlobal);
    }
}
