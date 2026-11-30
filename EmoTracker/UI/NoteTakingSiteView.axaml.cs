#nullable enable
using EmoTracker.Data.Abstracts;
using EmoTracker.UI.Copies;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace EmoTracker.UI;

public partial class NoteTakingSiteView : UserControl
{
    public static readonly IValueConverter NullToFalseConverter =
        new FuncValueConverter<object?, bool>(v => v != null);

    bool _bringNewNoteIntoView;

    public NoteTakingSiteView()
    {
        InitializeComponent();
        NotesItemsControl.ContainerPrepared += NotesItemsControl_ContainerPrepared;
    }

    void DeleteNoteButton_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: NoteCopy note } && DataContext is NoteTakingSiteCopy site)
        {
            site.RemoveNote(note);
        }
    }

    void AddNoteButton_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not NoteTakingSiteCopy site) { return; }

        _bringNewNoteIntoView = true;
        site.AddNote();
    }

    // The added note arrives with a later batch.
    void NotesItemsControl_ContainerPrepared(object? sender, ContainerPreparedEventArgs e)
    {
        if (!_bringNewNoteIntoView || e.Index != NotesItemsControl.ItemCount - 1) { return; }

        _bringNewNoteIntoView = false;
        var container = e.Container;
        Dispatcher.UIThread.Post(() => container.BringIntoView(), DispatcherPriority.Loaded);
    }

    T? FindParentDataContextOfType<T>(Visual? child) where T : class
    {
        if (child == null) { return null; }

        if (child is StyledElement se && se.DataContext is T result) { return result; }

        var parent = child.GetVisualParent();
        return FindParentDataContextOfType<T>(parent);
    }

    void RemoveNoteItemButton_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: ITrackableItem item } elem)
        {
            FindParentDataContextOfType<NoteCopy>(elem)?.RemoveItem(item);
        }
    }
}
