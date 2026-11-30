#nullable enable
using EmoTracker.Core;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Scripting;
using EmoTracker.Data.Settings;
using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace EmoTracker.UI.Converters;

public class StringToBrushConverter : Singleton<StringToBrushConverter>, IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string s || string.IsNullOrWhiteSpace(s)) { return null; }

        try
        {
            return Brush.Parse(s);
        }
        catch { }

        return null;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

public class AccessibilityLevelToBrushConverter : Singleton<AccessibilityLevelToBrushConverter>, IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var colorStr = "#333333";
        if (value is AccessibilityLevel level)
        {
            var c = ApplicationColors.Instance;
            colorStr = level switch
            {
                AccessibilityLevel.Normal => c.AccessibilityColorNormal,
                AccessibilityLevel.Cleared => c.AccessibilityColorCleared,
                AccessibilityLevel.None => c.AccessibilityColorNone,
                AccessibilityLevel.Partial => c.AccessibilityColorPartial,
                AccessibilityLevel.Inspect => c.AccessibilityColorInspect,
                AccessibilityLevel.SequenceBreak => c.AccessibilityColorSequenceBreak,
                AccessibilityLevel.Glitch => c.AccessibilityColorGlitch,
                AccessibilityLevel.Unlockable => c.AccessibilityColorUnlockable,
                _ => "#333333",
            };
        }

        try
        {
            return Brush.Parse(colorStr);
        }
        catch
        {
            return null;
        }
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

public class BoolToDropShadowEffectConverter : Singleton<BoolToDropShadowEffectConverter>, IValueConverter
{
    static readonly DropShadowDirectionEffect ShadowEffect = new DropShadowDirectionEffect
    {
        BlurRadius = 15,
        ShadowDepth = 0,
        Opacity = 0.8,
        Color = Colors.Black,
    };

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is true ? (object)ShadowEffect : null;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

public class NotificationTypeToBrushConverter : Singleton<NotificationTypeToBrushConverter>, IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var c = ApplicationColors.Instance;
        var colorStr = value is NotificationType t
            ? t switch
            {
                NotificationType.Celebration => c.NotificationCelebration,
                NotificationType.Warning => c.NotificationWarning,
                NotificationType.Error => c.NotificationError,
                _ => c.NotificationMessage,
            }
            : c.NotificationMessage;

        try { return Brush.Parse(colorStr); }
        catch { return Brush.Parse(c.NotificationMessage); }
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

public class PackageManagerForegroundConverter : Singleton<PackageManagerForegroundConverter>, IMultiValueConverter
{
    static readonly IBrush DefaultBrush = new SolidColorBrush(Color.Parse("#717171"));

    public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        var updatesAvailable = values.Count > 0 && values[0] is true;
        var currentHasUpdate = values.Count > 1 && values[1] is true;
        var anyInstalled = values.Count > 2 && values[2] is true;

        if (!anyInstalled)
        {
            return new SolidColorBrush(Color.Parse(ApplicationColors.Instance.StatusGenericActive));
        }

        if (currentHasUpdate)
        {
            return new SolidColorBrush(Color.Parse(ApplicationColors.Instance.StatusGenericWarning));
        }

        return updatesAvailable
            ? new SolidColorBrush(Color.Parse(ApplicationColors.Instance.StatusGenericActive))
            : (object)DefaultBrush;
    }
}
