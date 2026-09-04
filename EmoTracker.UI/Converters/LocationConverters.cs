#nullable enable annotations
using EmoTracker.Core;
using EmoTracker.Data.Locations;
using System;
using System.Collections.Generic;
using System.Globalization;

using Avalonia.Data.Converters;

namespace EmoTracker.UI.Converters
{
    public class MapLocationVisibilityConverter : Singleton<MapLocationVisibilityConverter>, IMultiValueConverter
    {
        public object Convert(IList<object> values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values.Count < 9) return true;

            bool forceVisible       = values[0] is true;
            bool forceInvisible     = values[1] is true;
            bool hasVisibleSections = values[2] is true;
            bool isCleared          = values[3] is AccessibilityLevel level
                                      && level == AccessibilityLevel.Cleared;
            bool hasAvailableItems  = values[4] is true;
            int  badgeCount         = values[5] is int bc ? bc : 0;
            bool notesEmpty         = values[6] is not false;
            bool displayAll         = values[7] is true;
            bool shiftPressed       = values[8] is true;

            if (forceInvisible) return false;
            if (forceVisible)   return true;

            if (!hasVisibleSections) return false;

            if (isCleared && !displayAll && !shiftPressed) return false;

            if (!hasAvailableItems && badgeCount == 0 && notesEmpty && !displayAll && !shiftPressed)
                return false;

            return true;
        }
    }

    public class ChestAccessibleConverter : Singleton<ChestAccessibleConverter>, IMultiValueConverter
    {
        public object Convert(IList<object> values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values.Count < 3) return true;
            bool isNone             = values[0] is AccessibilityLevel level && level == AccessibilityLevel.None;
            bool alwaysAllowSection = values[1] is true;
            bool alwaysAllowGlobal  = values[2] is true;
            return !(isNone && !alwaysAllowSection && !alwaysAllowGlobal);
        }
    }
}
