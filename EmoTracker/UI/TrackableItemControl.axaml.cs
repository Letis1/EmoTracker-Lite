#nullable enable annotations
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using EmoTracker.Data;
using System;
using System.Windows.Input;

namespace EmoTracker.UI
{
    public partial class TrackableItemControl : UserControl
    {
        public static readonly IValueConverter NullToZeroOpacityConverter =
            new FuncValueConverter<object?, double>(value => value == null ? 0.0 : 1.0);

        public static readonly IValueConverter FastToolTipsToDelayConverter =
            new FuncValueConverter<bool, int>(fast => fast ? 400 : 5000);

        public static readonly IValueConverter EmptyStringToNullConverter =
            new FuncValueConverter<string?, object?>(value => string.IsNullOrWhiteSpace(value) ? null : value);

        public interface IClickHandler
        {
            bool OnLeftClick(ITrackableItem item);
            bool OnRightClick(ITrackableItem item);
        }

        public TrackableItemControl()
        {
            mProgressCmd = new LeftClickCommand(this);
            mRegressCmd = new RightClickCommand(this);

            InitializeComponent();

            AddHandler(
                Avalonia.Input.InputElement.PointerPressedEvent,
                OnPreviewPointerPressed,
                Avalonia.Interactivity.RoutingStrategies.Tunnel);
        }

        protected override void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);
            // The template shows the UI copy. Clicks still go to the model item.
            Root.DataContext = TrackerCopies.ItemFor(DataContext as ITrackableItem);
        }

        private void OnPreviewPointerPressed(object? sender, Avalonia.Input.PointerPressedEventArgs e)
        {
            if (e.GetCurrentPoint(this).Properties.IsRightButtonPressed)
                e.Handled = true;
        }

        public static readonly StyledProperty<double> IconWidthProperty =
            AvaloniaProperty.Register<TrackableItemControl, double>(nameof(IconWidth), defaultValue: 32.0);

        public double IconWidth
        {
            get => GetValue(IconWidthProperty);
            set => SetValue(IconWidthProperty, value);
        }

        public static readonly StyledProperty<double> IconHeightProperty =
            AvaloniaProperty.Register<TrackableItemControl, double>(nameof(IconHeight), defaultValue: 32.0);

        public double IconHeight
        {
            get => GetValue(IconHeightProperty);
            set => SetValue(IconHeightProperty, value);
        }

        public static readonly AttachedProperty<bool> DisplayPotentialIconProperty =
            AvaloniaProperty.RegisterAttached<TrackableItemControl, AvaloniaObject, bool>(
                "DisplayPotentialIcon", defaultValue: false, inherits: true);

        public static bool GetDisplayPotentialIcon(AvaloniaObject obj) =>
            obj.GetValue(DisplayPotentialIconProperty);

        public static void SetDisplayPotentialIcon(AvaloniaObject obj, bool value) =>
            obj.SetValue(DisplayPotentialIconProperty, value);

        public static readonly AttachedProperty<bool> DisplayCapturableOnlyProperty =
            AvaloniaProperty.RegisterAttached<TrackableItemControl, AvaloniaObject, bool>(
                "DisplayCapturableOnly", defaultValue: false, inherits: true);

        public static bool GetDisplayCapturableOnly(AvaloniaObject obj) =>
            obj.GetValue(DisplayCapturableOnlyProperty);

        public static void SetDisplayCapturableOnly(AvaloniaObject obj, bool value) =>
            obj.SetValue(DisplayCapturableOnlyProperty, value);

        public static readonly AttachedProperty<double> BadgeFontSizeProperty =
            AvaloniaProperty.RegisterAttached<TrackableItemControl, AvaloniaObject, double>(
                "BadgeFontSize", defaultValue: 12.0, inherits: true);

        public static double GetBadgeFontSize(AvaloniaObject obj) =>
            obj.GetValue(BadgeFontSizeProperty);

        public static void SetBadgeFontSize(AvaloniaObject obj, double value) =>
            obj.SetValue(BadgeFontSizeProperty, value);

        public static readonly AttachedProperty<IClickHandler?> ClickHandlerProperty =
            AvaloniaProperty.RegisterAttached<TrackableItemControl, AvaloniaObject, IClickHandler?>(
                "ClickHandler", defaultValue: null, inherits: true);

        public static IClickHandler? GetClickHandler(AvaloniaObject obj) =>
            obj.GetValue(ClickHandlerProperty);

        public static void SetClickHandler(AvaloniaObject obj, IClickHandler? value) =>
            obj.SetValue(ClickHandlerProperty, value);

        #region --- Commands ---

        private class LeftClickCommand : ICommand
        {
            private readonly AvaloniaObject mOwner;

            public LeftClickCommand(AvaloniaObject owner)
            {
                mOwner = owner;
            }

            public event EventHandler? CanExecuteChanged;

            public void NotifyCanExecutedChanged()
            {
                CanExecuteChanged?.Invoke(this, EventArgs.Empty);
            }

            public bool CanExecute(object? parameter) => true;

            public void Execute(object? parameter)
            {
                if ((mOwner as StyledElement)?.DataContext is not ITrackableItem item) { return; }

                IClickHandler? interrupt = GetClickHandler(mOwner);
                if (interrupt != null && interrupt.OnLeftClick(item)) { return; }

                SubmitClick(item, left: true);
            }
        }

        private class RightClickCommand : ICommand
        {
            private readonly AvaloniaObject mOwner;

            public RightClickCommand(AvaloniaObject owner)
            {
                mOwner = owner;
            }

            public event EventHandler? CanExecuteChanged;

            public void NotifyCanExecutedChanged()
            {
                CanExecuteChanged?.Invoke(this, EventArgs.Empty);
            }

            public bool CanExecute(object? parameter) => true;

            public void Execute(object? parameter)
            {
                if ((mOwner as StyledElement)?.DataContext is not ITrackableItem item) { return; }

                IClickHandler? interrupt = GetClickHandler(mOwner);
                if (interrupt != null && interrupt.OnRightClick(item)) { return; }

                SubmitClick(item, left: false);
            }
        }

        // The pack's click handling runs on the tracker, and the item stays pending until its new state arrives.
        internal static void SubmitClick(ITrackableItem item, bool left)
        {
            string description = $"Updating {TrackerCopies.ItemFor(item)?.Name ?? "an item"}";
            TrackerRequests.Submit(description, item, () =>
            {
                if (item.IgnoreUserInput) { return; }

                Data.Sessions.TrackerState? state = (item as ModelTypeBase)?.OwnerState;
                using (new LocationDatabase.SuspendRefreshScope(state?.Locations))
                {
                    if (left)
                    {
                        item.OnLeftClick();
                    }
                    else
                    {
                        item.OnRightClick();
                    }
                }
            });
        }

        public ICommand OnLeftClickCommand => mProgressCmd;
        public ICommand OnRightClickCommand => mRegressCmd;

        private readonly LeftClickCommand mProgressCmd;
        private readonly RightClickCommand mRegressCmd;

        #endregion

        private void Grid_PointerReleased(object sender, Avalonia.Input.PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton == Avalonia.Input.MouseButton.Right)
            {
                mRegressCmd.Execute(DataContext);
                e.Handled = true;
            }
        }
    }
}
