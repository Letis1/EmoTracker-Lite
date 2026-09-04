#nullable enable annotations
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using EmoTracker.Data;
using System;
using System.Globalization;

namespace EmoTracker.UI
{
    public partial class NoteTakingSiteView : UserControl
    {
        public static readonly IValueConverter NullToFalseConverter =
            new FuncValueConverter<object?, bool>(v => v != null);

        public NoteTakingSiteView()
        {
            InitializeComponent();
        }

        private void DeleteNoteButton_Click(object? sender, RoutedEventArgs e)
        {
            if (sender is Control elem)
            {
                Data.Notes.Note? note = elem.DataContext as Data.Notes.Note;
                if (note != null)
                {
                    INoteTaking? noteContainer = DataContext as INoteTaking;
                    noteContainer?.RemoveNote(note);
                }
            }
        }

        private void AddNoteButton_Click(object? sender, RoutedEventArgs e)
        {
            INoteTaking? noteContainer = DataContext as INoteTaking;
            if (noteContainer != null)
            {
                var note = new Data.Notes.MarkdownTextWithItemsNote();
                noteContainer.AddNote(note);

                if (NotesItemsControl.ItemCount > 0)
                {
                    Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                    {
                        var panel = NotesItemsControl.ItemsPanelRoot;
                        if (panel != null && panel.Children.Count > 0)
                        {
                            var last = panel.Children[panel.Children.Count - 1];
                            last.BringIntoView();
                        }
                    }, Avalonia.Threading.DispatcherPriority.Loaded);
                }
            }
        }

        private T? FindParentDataContextOfType<T>(Visual? child) where T : class
        {
            if (child == null)
                return null;

            if (child is StyledElement se && se.DataContext is T result)
                return result;

            Visual? parent = child.GetVisualParent();
            return FindParentDataContextOfType<T>(parent);
        }

        private void RemoveNoteItemButton_Click(object? sender, RoutedEventArgs e)
        {
            if (sender is Control elem)
            {
                ITrackableItem? item = elem.DataContext as ITrackableItem;
                if (item != null)
                {
                    IItemCollection? items = FindParentDataContextOfType<IItemCollection>(elem);
                    items?.RemoveItem(item);
                }
            }
        }
    }
}
