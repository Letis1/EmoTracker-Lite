#nullable enable
using EmoTracker.UI.Controls;
using EmoTracker.UI.Copies;
using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace EmoTracker.UI.Notes;

public partial class MarkdownTextNoteControl : ObservableUserControl
{
    public MarkdownTextNoteControl()
    {
        InitializeComponent();

        MarkdownSourceEditor.KeyDown += MarkdownSourceEditor_KeyDown;
        MarkdownSourceEditor.LostFocus += MarkdownSourceEditor_LostFocus;

        UpdateEditButtonVisibility();
    }

    public bool IsEditModeEnabled
    {
        get;
        set
        {
            if (field == value) { return; }

            field = value;

            MarkdownSourceEditor.IsVisible = value;
            MarkdownViewerControl.IsVisible = !value;

            if (!value && MarkdownSourceEditor.IsFocused)
            {
                TopLevel.GetTopLevel(this)?.FocusManager.Focus(null);
            }

            UpdateEditButtonVisibility();
        }
    } = false;

    public bool MarkdownSourceEmpty
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                UpdateEditButtonVisibility();
            }
        }
    } = true;

    bool _editorContainerIsPointerOver = false;

    void UpdateEditButtonVisibility()
    {
        if (EditButton == null) { return; }

        var showEdit = IsEnabled
                       && !IsEditModeEnabled
                       && (_editorContainerIsPointerOver || MarkdownSourceEmpty);

        EditButton.IsVisible = showEdit;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        EditorContainer.PointerEntered += EditorContainer_PointerEntered;
        EditorContainer.PointerExited += EditorContainer_PointerExited;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);

        EditorContainer.PointerEntered -= EditorContainer_PointerEntered;
        EditorContainer.PointerExited -= EditorContainer_PointerExited;
    }

    INotifyPropertyChanged? _dataContextObservable;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        _dataContextObservable?.PropertyChanged -= DataContext_PropertyChanged;

        _dataContextObservable = DataContext as INotifyPropertyChanged;

        _dataContextObservable?.PropertyChanged += DataContext_PropertyChanged;

        SyncMarkdownSourceEmpty();
    }

    void DataContext_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is "MarkdownSourceEmpty" or "MarkdownSource")
        {
            SyncMarkdownSourceEmpty();
        }
    }

    void SyncMarkdownSourceEmpty()
    {
        var empty = true;
        if (DataContext is NoteCopy note)
        {
            empty = note.MarkdownSourceEmpty;
        }

        MarkdownSourceEmpty = empty;
    }

    void EditorContainer_PointerEntered(object? sender, PointerEventArgs e)
    {
        _editorContainerIsPointerOver = true;
        UpdateEditButtonVisibility();
    }

    void EditorContainer_PointerExited(object? sender, PointerEventArgs e)
    {
        _editorContainerIsPointerOver = false;
        UpdateEditButtonVisibility();
    }

    void MarkdownSourceEditor_LostFocus(object? sender, RoutedEventArgs e)
    {
        IsEditModeEnabled = false;
    }

    void MarkdownSourceEditor_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            IsEditModeEnabled = false;
            e.Handled = true;
        }
    }

    void EditButton_Click(object? sender, RoutedEventArgs e)
    {
        IsEditModeEnabled = true;
        Dispatcher.UIThread.Post(
            () => MarkdownSourceEditor.Focus(),
            DispatcherPriority.Loaded);
    }
}
