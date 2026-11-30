#nullable enable
using EmoTracker.Data;
using EmoTracker.Data.Abstracts;
using EmoTracker.UI.Copies;
using EmoTracker.UI.Requests;
using System;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace EmoTracker.UI;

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
        _progressCmd = new LeftClickCommand(this);
        _regressCmd = new RightClickCommand(this);

        InitializeComponent();

        AddHandler(
            PointerPressedEvent,
            OnPreviewPointerPressed,
            RoutingStrategies.Tunnel);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        // The template shows the UI copy. Clicks still go to the model item.
        Root.DataContext = TrackerCopies.ItemFor(DataContext as ITrackableItem);
    }

    void OnPreviewPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsRightButtonPressed)
        {
            e.Handled = true;
        }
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

    public static bool GetDisplayPotentialIcon(AvaloniaObject obj)
    {
        return obj.GetValue(DisplayPotentialIconProperty);
    }

    public static void SetDisplayPotentialIcon(AvaloniaObject obj, bool value)
    {
        obj.SetValue(DisplayPotentialIconProperty, value);
    }

    public static readonly AttachedProperty<bool> DisplayCapturableOnlyProperty =
        AvaloniaProperty.RegisterAttached<TrackableItemControl, AvaloniaObject, bool>(
            "DisplayCapturableOnly", defaultValue: false, inherits: true);

    public static bool GetDisplayCapturableOnly(AvaloniaObject obj)
    {
        return obj.GetValue(DisplayCapturableOnlyProperty);
    }

    public static void SetDisplayCapturableOnly(AvaloniaObject obj, bool value)
    {
        obj.SetValue(DisplayCapturableOnlyProperty, value);
    }

    public static readonly AttachedProperty<double> BadgeFontSizeProperty =
        AvaloniaProperty.RegisterAttached<TrackableItemControl, AvaloniaObject, double>(
            "BadgeFontSize", defaultValue: 12.0, inherits: true);

    public static double GetBadgeFontSize(AvaloniaObject obj)
    {
        return obj.GetValue(BadgeFontSizeProperty);
    }

    public static void SetBadgeFontSize(AvaloniaObject obj, double value)
    {
        obj.SetValue(BadgeFontSizeProperty, value);
    }

    public static readonly AttachedProperty<IClickHandler?> ClickHandlerProperty =
        AvaloniaProperty.RegisterAttached<TrackableItemControl, AvaloniaObject, IClickHandler?>(
            "ClickHandler", defaultValue: null, inherits: true);

    public static IClickHandler? GetClickHandler(AvaloniaObject obj)
    {
        return obj.GetValue(ClickHandlerProperty);
    }

    public static void SetClickHandler(AvaloniaObject obj, IClickHandler? value)
    {
        obj.SetValue(ClickHandlerProperty, value);
    }

    #region --- Commands ---

    class LeftClickCommand(AvaloniaObject owner) : ICommand
    {
        readonly AvaloniaObject _owner = owner;

        public event EventHandler? CanExecuteChanged;

        public void NotifyCanExecutedChanged()
        {
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }

        public bool CanExecute(object? parameter)
        {
            return true;
        }

        public void Execute(object? parameter)
        {
            if ((_owner as StyledElement)?.DataContext is not ITrackableItem item) { return; }

            var interrupt = GetClickHandler(_owner);
            if (interrupt != null && interrupt.OnLeftClick(item)) { return; }

            SubmitClick(item, left: true);
        }
    }

    class RightClickCommand(AvaloniaObject owner) : ICommand
    {
        readonly AvaloniaObject _owner = owner;

        public event EventHandler? CanExecuteChanged;

        public void NotifyCanExecutedChanged()
        {
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }

        public bool CanExecute(object? parameter)
        {
            return true;
        }

        public void Execute(object? parameter)
        {
            if ((_owner as StyledElement)?.DataContext is not ITrackableItem item) { return; }

            var interrupt = GetClickHandler(_owner);
            if (interrupt != null && interrupt.OnRightClick(item)) { return; }

            SubmitClick(item, left: false);
        }
    }

    // The pack's click handling runs on the tracker, and the item stays pending until its new state arrives.
    internal static void SubmitClick(ITrackableItem item, bool left)
    {
        var description = $"Updating {TrackerCopies.ItemFor(item)?.Name ?? "an item"}";
        TrackerRequests.Submit(description, item, () =>
        {
            if (item.IgnoreUserInput) { return; }

            var state = (item as ModelTypeBase)?.OwnerState;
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

    public ICommand OnLeftClickCommand => _progressCmd;
    public ICommand OnRightClickCommand => _regressCmd;

    readonly LeftClickCommand _progressCmd;
    readonly RightClickCommand _regressCmd;

    #endregion

    void Grid_PointerReleased(object sender, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton == MouseButton.Right)
        {
            _regressCmd.Execute(DataContext);
            e.Handled = true;
        }
    }
}
