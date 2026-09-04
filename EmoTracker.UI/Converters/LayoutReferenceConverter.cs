using EmoTracker.Core;
using EmoTracker.Data.Layout;
using EmoTracker.Data.Sessions;
using System;
using System.Globalization;

using Avalonia.Data.Converters;

namespace EmoTracker.UI.Converters
{
    public class LayoutReferenceConverter : Singleton<LayoutReferenceConverter>, IValueConverter
    {
        public static Func<LayoutManager> ActiveLayoutsResolver { get; set; }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var layouts = ActiveLayoutsResolver?.Invoke();
            if (layouts == null) return null;

            if (value != null)
            {
                try
                {
                    return layouts.FindLayout(value.ToString());
                }
                catch { }
            }

            if (parameter != null)
            {
                try
                {
                    return layouts.FindLayout(parameter.ToString());
                }
                catch { }
            }

            return null;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
