#nullable enable
using EmoTracker.Data.Layout;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Media;
using EmoTracker.UI.Controls;
using EmoTracker.UI.Copies;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Location = EmoTracker.Data.Locations.Location;
using Orientation = Avalonia.Layout.Orientation;

namespace EmoTracker.UI;

public partial class LocationMapControl : ObservableUserControl
{
    bool _shiftKeyDown = false;

    public LocationMapControl()
    {
        InitializeComponent();
        AttachedToVisualTree += LocationMapControl_Loaded;
        DetachedFromVisualTree += LocationMapControl_Unloaded;
        DoubleTapped += LocationMapControl_DoubleTapped;
        LocationDetails.Opened += LocationDetails_Opened;
        LocationDetails.Closed += LocationDetails_Closed;
        BadgeDetails.Closed += (s, e) => BadgeDetails.IsOpen = false;
        BadgeItemsControl.ItemsSource = _badgeImages;
    }

    void LocationMapControl_Loaded(object? sender, VisualTreeAttachmentEventArgs e)
    {
        var w = (Application.Current?.ApplicationLifetime
            as IClassicDesktopStyleApplicationLifetime)?.MainWindow as MainWindow;
        if (w != null)
        {
            w.OnGlobalPreviewKeyDown += MainWindow_OnGlobalPreviewKeyEvent;
            w.OnGlobalPreviewKeyUp += MainWindow_OnGlobalPreviewKeyEvent;
        }

        Dispatcher.UIThread.Post(UpdateMapOrientation,
            DispatcherPriority.Loaded);
    }

    void LocationMapControl_Unloaded(object? sender, VisualTreeAttachmentEventArgs e)
    {
        var w = (Application.Current?.ApplicationLifetime
            as IClassicDesktopStyleApplicationLifetime)?.MainWindow as MainWindow;
        if (w != null)
        {
            w.OnGlobalPreviewKeyDown -= MainWindow_OnGlobalPreviewKeyEvent;
            w.OnGlobalPreviewKeyUp -= MainWindow_OnGlobalPreviewKeyEvent;
        }

        LocationDetails.IsOpen = false;
        var topLevel = TopLevel.GetTopLevel(this);
        topLevel?.RemoveHandler(PointerPressedEvent, TopLevel_PointerPressedTunnel);
    }

    void MainWindow_OnGlobalPreviewKeyEvent(object? sender, KeyEventArgs e)
    {
        _shiftKeyDown = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        NotifyPropertyChanged(nameof(IsShiftPressed));
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        var oldAspect = e.PreviousSize.Height > e.PreviousSize.Width;
        var newAspect = e.NewSize.Height > e.NewSize.Width;

        if (oldAspect != newAspect)
        {
            NotifyPropertyChanged(nameof(UseVerticalOrientation));
            NotifyPropertyChanged(nameof(EffectiveMapOrientation));
            UpdateMapOrientation();
        }

        base.OnSizeChanged(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DataContextProperty)
        {
            NotifyPropertyChanged(nameof(EffectiveMapOrientation));
            UpdateMapOrientation();
        }
    }

    void UpdateMapOrientation()
    {
        var panel = MapsItemsControl.GetVisualDescendants()
            .OfType<StackPanel>()
            .FirstOrDefault(p => p.Name == "MapsPanel");
        panel?.Orientation = EffectiveMapOrientation;
    }


    #region -- Details View --

    Control? _detailsTarget;
    Location? _detailsLocation;

    public Control? DetailsTarget
    {
        get => _detailsTarget;
        set
        {
            SetProperty(ref _detailsTarget, value);
            if (_detailsTarget != null)
            {
                BadgeDetails.IsOpen = false;
                LocationDetailsContent.DataContext = _detailsLocation;
                LocationDetails.PlacementTarget = _detailsTarget;
                LocationDetails.IsOpen = true;
            }
        }
    }

    public Location? DetailsLocation
    {
        get => _detailsLocation;
        set => SetProperty(ref _detailsLocation, value);
    }

    void LocationDetails_Opened(object? sender, EventArgs e)
    {
        var topLevel = TopLevel.GetTopLevel(this);
        topLevel?.AddHandler(PointerPressedEvent, TopLevel_PointerPressedTunnel, RoutingStrategies.Tunnel);
    }

    void LocationDetails_Closed(object? sender, EventArgs e)
    {
        LocationDetails.IsOpen = false;
        var topLevel = TopLevel.GetTopLevel(this);
        topLevel?.RemoveHandler(PointerPressedEvent, TopLevel_PointerPressedTunnel);
    }

    void TopLevel_PointerPressedTunnel(object? sender, PointerPressedEventArgs e)
    {
        if (!LocationDetails.IsOpen) { return; }

        // Each open popup is its own visual root, so a press in a popup opened from
        // inside this one looks like a press outside it. The logical tree stays
        // connected across both, so walk that.
        for (var l = e.Source as ILogical; l != null; l = l.LogicalParent)
        {
            if (ReferenceEquals(l, LocationDetails)) { return; }
        }

        LocationDetails.IsOpen = false;
    }

    #endregion

    #region -- Badges Display --

    Control? _badgesTarget;
    Location? _badgesLocation;

    public Control? BadgesTarget
    {
        get => _badgesTarget;
        set
        {
            if (SetProperty(ref _badgesTarget, value))
            {
                if (_badgesTarget != null)
                {
                    BadgeDetails.PlacementTarget = _badgesTarget;
                    BadgeDetails.IsOpen = false;
                    BadgeDetails.IsOpen = true;
                }
                else
                {
                    BadgeDetails.IsOpen = false;
                }
            }
        }
    }

    public Location? BadgesLocation
    {
        get => _badgesLocation;
        set => SetProperty(ref _badgesLocation, value);
    }

    readonly ObservableCollection<ImageReference> _badgeImages = [];

    public IReadOnlyList<ImageReference> BadgeImages => _badgeImages;

    void CollectBadgeImages(Location? location)
    {
        _badgeImages.Clear();

        var copy = TrackerCopies.LocationFor(location);
        if (copy != null)
        {
            var items = new HashSet<ItemCopy>();
            foreach (var s in copy.Sections)
            {
                if (s.CapturedItem != null)
                {
                    items.Add(s.CapturedItem);
                }
            }

            foreach (var note in copy.NoteTakingSite?.Notes ?? [])
            {
                if (note.Items != null)
                {
                    foreach (var item in note.Items)
                    {
                        var itemCopy = TrackerCopies.ItemFor(item);
                        if (itemCopy != null)
                        {
                            items.Add(itemCopy);
                        }
                    }
                }
            }

            foreach (var item in items)
            {
                if (item.PotentialIcon != null)
                {
                    _badgeImages.Add(item.PotentialIcon);
                }
            }
        }
    }

    Control? FindDataContextRoot(Control? element)
    {
        if (element != null)
        {
            var context = element.DataContext;
            while (element.Parent is Control parent && parent.DataContext == context)
            {
                element = parent;
            }
        }

        return element;
    }

    #endregion

    public bool UseVerticalOrientation => Bounds.Height > Bounds.Width;

    public Orientation EffectiveMapOrientation
    {
        get
        {
            return DataContext is MapPanelCopy mapPanel
                ? mapPanel.Orientation switch
                {
                    MapPanel.MapOrientation.Vertical => Orientation.Vertical,
                    MapPanel.MapOrientation.Horizontal => Orientation.Horizontal,
                    MapPanel.MapOrientation.Auto => UseVerticalOrientation
                        ? Orientation.Vertical
                        : Orientation.Horizontal,
                    _ => Orientation.Horizontal,
                }
                : Orientation.Horizontal;
        }
    }

    public bool IsShiftPressed => _shiftKeyDown && IsPointerOver;

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        NotifyPropertyChanged(nameof(IsShiftPressed));

        var element = e.Source as Control;
        if (element != null)
        {
            var data = element.DataContext as MapLocation;
            if (data != null)
            {
                if (data.Location != BadgesLocation || BadgesTarget == null)
                {
                    CollectBadgeImages(data.Location);

                    if (_badgeImages.Count > 0)
                    {
                        BadgesLocation = data.Location;
                        BadgesTarget = element;
                    }
                    else
                    {
                        BadgesLocation = null;
                        BadgesTarget = null;
                    }
                }
            }
            else
            {
                BadgesTarget = null;
            }
        }

        base.OnPointerMoved(e);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        var props = e.GetCurrentPoint(this).Properties;

        if (props.IsLeftButtonPressed)
        {
            var element = e.Source as Control;
            if (element != null)
            {
                var data = element.DataContext as MapLocation;
                if (data != null)
                {
                    DetailsLocation = data.Location;
                    DetailsTarget = element;
                    e.Handled = true;
                }
            }
        }
        else if (props.IsRightButtonPressed)
        {
            var element = e.Source as Control;
            if (element != null)
            {
                var data = element.DataContext as MapLocation;
                if (data != null)
                {
                    if (!_shiftKeyDown)
                    {
                        data.Location.FullClearAllPossible();
                        data.Location.ModifiedByUser = true;
                        e.Handled = true;
                    }
                }
            }
        }

        base.OnPointerPressed(e);
    }

    public void OpenDetailsFor(MapLocation ml, Control mapView, Rect pinRect)
    {
        if (ml.Location == null) { return; }

        BadgeDetails.IsOpen = false;
        _detailsLocation = ml.Location;
        _detailsTarget = mapView;
        LocationDetailsContent.DataContext = ml.Location;
        LocationDetails.PlacementTarget = mapView;
        LocationDetails.PlacementRect = pinRect;
        LocationDetails.IsOpen = true;
    }

    public void ShowBadgesFor(MapLocation ml, Control mapView, Rect pinRect)
    {
        if (ml.Location == null)
        {
            HideBadges();
            return;
        }

        if (ReferenceEquals(ml.Location, _badgesLocation) && BadgeDetails.IsOpen) { return; }

        CollectBadgeImages(ml.Location);
        if (_badgeImages.Count > 0)
        {
            _badgesLocation = ml.Location;
            _badgesTarget = mapView;
            BadgeDetails.PlacementTarget = mapView;
            BadgeDetails.PlacementRect = pinRect;
            BadgeDetails.IsOpen = false;
            BadgeDetails.IsOpen = true;
        }
        else
        {
            HideBadges();
        }
    }

    public void HideBadges()
    {
        _badgesLocation = null;
        _badgesTarget = null;
        BadgeDetails.IsOpen = false;
    }

    public void ClearLocationRequested(MapLocation ml)
    {
        var location = TrackerCopies.MapLocationFor(ml)?.Location;
        if (location == null || _shiftKeyDown) { return; }

        location.ClearAll();
    }

    public void PinLocationRequested(MapLocation ml)
    {
        var location = TrackerCopies.MapLocationFor(ml)?.Location;
        if (location == null) { return; }

        location.Pinned = true;
        LocationDetails.IsOpen = false;
    }

    void LocationMapControl_DoubleTapped(object? sender, TappedEventArgs e)
    {
        var element = e.Source as Control;
        var data = element?.DataContext as MapLocation;
        if (data?.Location != null)
        {
            data.Location.Pinned = true;
            LocationDetails.IsOpen = false;
            e.Handled = true;
        }
    }
}
