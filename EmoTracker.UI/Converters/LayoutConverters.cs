#nullable enable annotations
using EmoTracker.Core;
using EmoTracker.Data.Layout;
using System;
using System.Collections.Generic;
using System.Globalization;

using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data.Converters;

namespace EmoTracker.UI.Converters
{
    public class StringToDockConverter : Singleton<StringToDockConverter>, IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string s && !string.IsNullOrEmpty(s) &&
                Enum.TryParse<Dock>(s, ignoreCase: true, out var result))
                return result;
            return Dock.Left;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    public class OrientationToPreserveDimensionConverter : Singleton<OrientationToPreserveDimensionConverter>, IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is Orientation orientation)
            {
                return orientation == Orientation.Horizontal
                    ? PreserveDimension.Height
                    : PreserveDimension.Width;
            }
            return PreserveDimension.None;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    public class PanelStyleToTemplateConverter : Singleton<PanelStyleToTemplateConverter>, IMultiValueConverter
    {
        public object Convert(IList<object> values, Type targetType, object parameter, CultureInfo culture)
        {
            var style = values.Count > 0 && values[0] is PanelStyle ps ? ps : PanelStyle.Stack;
            var orientation = Avalonia.Layout.Orientation.Vertical;
            if (values.Count > 1 && values[1] is Orientation dataOrientation
                && dataOrientation == Orientation.Horizontal)
            {
                orientation = Avalonia.Layout.Orientation.Horizontal;
            }

            if (style == PanelStyle.Wrap)
                return new FuncTemplate<Panel?>(() => new WrapPanel { Orientation = orientation });
            else
                return new FuncTemplate<Panel?>(() => new StackPanel { Orientation = orientation });
        }
    }
}
