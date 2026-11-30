#nullable enable
using EmoTracker.Data.Settings;
using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace EmoTracker.UI;

public partial class NoteTakingIconPopup : UserControl
{
    public static readonly StyledProperty<string> EmptyForegroundProperty =
        AvaloniaProperty.Register<NoteTakingIconPopup, string>(nameof(EmptyForeground), "#F5F5F5");

    public string EmptyForeground
    {
        get => GetValue(EmptyForegroundProperty);
        set => SetValue(EmptyForegroundProperty, value);
    }

    public static readonly IMultiValueConverter EmptyToForegroundConverter =
        new FuncMultiValueConverter<object?, IBrush?>(values =>
        {
            var list = new List<object?>(values);
            var empty = list.Count > 0 && list[0] is true;
            var emptyColor = list.Count > 1 && list[1] is string s ? s : "#F5F5F5";
            return empty
                ? new SolidColorBrush(Color.Parse(emptyColor))
                : new SolidColorBrush(Color.Parse(ApplicationColors.Instance.StatusGenericActive));
        });

    public NoteTakingIconPopup()
    {
        InitializeComponent();
    }

    public Popup PopupInstance => NotesPopup;

    void OpenNotesButton_IsCheckedChanged(object? sender, RoutedEventArgs e)
    {
        NotesPopup.IsOpen = OpenNotesButton.IsChecked == true;
    }

    void NotesPopup_Closed(object? sender, EventArgs e)
    {
        if (OpenNotesButton.IsChecked == true)
        {
            OpenNotesButton.IsChecked = false;
        }
    }
}
