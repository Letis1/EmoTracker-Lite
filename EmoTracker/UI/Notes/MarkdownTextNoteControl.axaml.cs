#nullable enable annotations
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using EmoTracker.UI.Controls;
using System;
using System.ComponentModel;

namespace EmoTracker.UI.Notes
{
    public partial class MarkdownTextNoteControl : ObservableUserControl
    {
        public MarkdownTextNoteControl()
        {
            InitializeComponent();

            MarkdownSourceEditor.KeyDown += MarkdownSourceEditor_KeyDown;
            MarkdownSourceEditor.LostFocus += MarkdownSourceEditor_LostFocus;

            UpdateEditButtonVisibility();
        }

        bool mbIsEditModeEnabled = false;

        public bool IsEditModeEnabled
        {
            get => mbIsEditModeEnabled;
            set
            {
                if (mbIsEditModeEnabled == value) return;
                mbIsEditModeEnabled = value;

                MarkdownSourceEditor.IsVisible = value;
                MarkdownViewerControl.IsVisible = !value;

                if (!value && MarkdownSourceEditor.IsFocused)
                    TopLevel.GetTopLevel(this)?.FocusManager?.ClearFocus();

                UpdateEditButtonVisibility();
            }
        }

        private bool mbMarkdownSourceEmpty = true;

        public bool MarkdownSourceEmpty
        {
            get => mbMarkdownSourceEmpty;
            set
            {
                if (SetProperty(ref mbMarkdownSourceEmpty, value))
                    UpdateEditButtonVisibility();
            }
        }

        private bool mbEditorContainerIsPointerOver = false;

        private void UpdateEditButtonVisibility()
        {
            if (EditButton == null)
                return;

            bool showEdit = IsEnabled
                            && !mbIsEditModeEnabled
                            && (mbEditorContainerIsPointerOver || mbMarkdownSourceEmpty);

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

        private INotifyPropertyChanged? _dataContextObservable;

        protected override void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);

            if (_dataContextObservable != null)
                _dataContextObservable.PropertyChanged -= DataContext_PropertyChanged;

            _dataContextObservable = DataContext as INotifyPropertyChanged;

            if (_dataContextObservable != null)
                _dataContextObservable.PropertyChanged += DataContext_PropertyChanged;

            SyncMarkdownSourceEmpty();
        }

        private void DataContext_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is "MarkdownSourceEmpty" or "MarkdownSource")
                SyncMarkdownSourceEmpty();
        }

        private void SyncMarkdownSourceEmpty()
        {
            bool empty = true;
            if (DataContext is Data.Notes.MarkdownTextNote note)
                empty = note.MarkdownSourceEmpty;
            MarkdownSourceEmpty = empty;
        }

        private void EditorContainer_PointerEntered(object? sender, PointerEventArgs e)
        {
            mbEditorContainerIsPointerOver = true;
            UpdateEditButtonVisibility();
        }

        private void EditorContainer_PointerExited(object? sender, PointerEventArgs e)
        {
            mbEditorContainerIsPointerOver = false;
            UpdateEditButtonVisibility();
        }

        private void MarkdownSourceEditor_LostFocus(object? sender, RoutedEventArgs e)
        {
            IsEditModeEnabled = false;
        }

        private void MarkdownSourceEditor_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                IsEditModeEnabled = false;
                e.Handled = true;
            }
        }

        private void EditButton_Click(object? sender, RoutedEventArgs e)
        {
            IsEditModeEnabled = true;
            Avalonia.Threading.Dispatcher.UIThread.Post(
                () => MarkdownSourceEditor.Focus(),
                Avalonia.Threading.DispatcherPriority.Loaded);
        }
    }
}
