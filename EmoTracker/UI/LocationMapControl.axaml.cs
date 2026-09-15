#nullable enable annotations
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using EmoTracker.Data;
using EmoTracker.Data.Layout;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Media;
using EmoTracker.UI.Controls;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Location = EmoTracker.Data.Locations.Location;

namespace EmoTracker.UI
{
    public partial class LocationMapControl : ObservableUserControl
    {
        private bool mShiftKeyDown = false;

        public LocationMapControl()
        {
            InitializeComponent();
            this.AttachedToVisualTree += LocationMapControl_Loaded;
            this.DetachedFromVisualTree += LocationMapControl_Unloaded;
            this.DoubleTapped += LocationMapControl_DoubleTapped;
            LocationDetails.Opened += LocationDetails_Opened;
            LocationDetails.Closed += LocationDetails_Closed;
            BadgeDetails.Closed   += (s, e) => BadgeDetails.IsOpen = false;
            BadgeItemsControl.ItemsSource = mBadgeImages;
        }

        private void LocationMapControl_Loaded(object? sender, VisualTreeAttachmentEventArgs e)
        {
            MainWindow? w = (Avalonia.Application.Current?.ApplicationLifetime
                as IClassicDesktopStyleApplicationLifetime)?.MainWindow as MainWindow;
            if (w != null)
            {
                w.OnGlobalPreviewKeyDown += MainWindow_OnGlobalPreviewKeyEvent;
                w.OnGlobalPreviewKeyUp += MainWindow_OnGlobalPreviewKeyEvent;
            }

            Avalonia.Threading.Dispatcher.UIThread.Post(UpdateMapOrientation,
                Avalonia.Threading.DispatcherPriority.Loaded);
        }

        private void LocationMapControl_Unloaded(object? sender, VisualTreeAttachmentEventArgs e)
        {
            MainWindow? w = (Avalonia.Application.Current?.ApplicationLifetime
                as IClassicDesktopStyleApplicationLifetime)?.MainWindow as MainWindow;
            if (w != null)
            {
                w.OnGlobalPreviewKeyDown -= MainWindow_OnGlobalPreviewKeyEvent;
                w.OnGlobalPreviewKeyUp -= MainWindow_OnGlobalPreviewKeyEvent;
            }

            LocationDetails.IsOpen = false;
            var topLevel = TopLevel.GetTopLevel(this);
            if (topLevel != null)
            {
                topLevel.RemoveHandler(PointerPressedEvent, TopLevel_PointerPressedTunnel);
            }
        }

        private void MainWindow_OnGlobalPreviewKeyEvent(object? sender, KeyEventArgs e)
        {
            mShiftKeyDown = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
            NotifyPropertyChanged(nameof(IsShiftPressed));
        }

        protected override void OnSizeChanged(SizeChangedEventArgs e)
        {
            bool bOldAspect = e.PreviousSize.Height > e.PreviousSize.Width;
            bool bNewAspect = e.NewSize.Height > e.NewSize.Width;

            if (bOldAspect != bNewAspect)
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

        private void UpdateMapOrientation()
        {
            var panel = MapsItemsControl.GetVisualDescendants()
                .OfType<StackPanel>()
                .FirstOrDefault(p => p.Name == "MapsPanel");
            if (panel != null)
                panel.Orientation = EffectiveMapOrientation;
        }


        #region -- Details View --

        private Control? mDetailsTarget;
        private Location? mDetailsLocation;

        public Control? DetailsTarget
        {
            get => mDetailsTarget;
            set
            {
                SetProperty(ref mDetailsTarget, value);
                if (mDetailsTarget != null)
                {
                    BadgeDetails.IsOpen = false;
                    LocationDetailsContent.DataContext = mDetailsLocation;
                    LocationDetails.PlacementTarget = mDetailsTarget;
                    LocationDetails.IsOpen = true;
                }
            }
        }

        public Location? DetailsLocation
        {
            get => mDetailsLocation;
            set => SetProperty(ref mDetailsLocation, value);
        }

        private void LocationDetails_Opened(object? sender, EventArgs e)
        {
            var topLevel = TopLevel.GetTopLevel(this);
            if (topLevel != null)
            {
                topLevel.AddHandler(PointerPressedEvent, TopLevel_PointerPressedTunnel, RoutingStrategies.Tunnel);
            }
        }

        private void LocationDetails_Closed(object? sender, EventArgs e)
        {
            LocationDetails.IsOpen = false;
            var topLevel = TopLevel.GetTopLevel(this);
            if (topLevel != null)
            {
                topLevel.RemoveHandler(PointerPressedEvent, TopLevel_PointerPressedTunnel);
            }
        }

        private void TopLevel_PointerPressedTunnel(object? sender, PointerPressedEventArgs e)
        {
            if (!LocationDetails.IsOpen)
                return;

            // Each open popup is its own visual root, so a press in a popup opened from
            // inside this one looks like a press outside it. The logical tree stays
            // connected across both, so walk that.
            for (ILogical? l = e.Source as ILogical; l != null; l = l.LogicalParent)
            {
                if (ReferenceEquals(l, LocationDetails))
                    return;
            }

            LocationDetails.IsOpen = false;
        }

        #endregion

        #region -- Badges Display --

        private Control? mBadgesTarget;
        private Location? mBadgesLocation;

        public Control? BadgesTarget
        {
            get => mBadgesTarget;
            set
            {
                if (SetProperty(ref mBadgesTarget, value))
                {
                    if (mBadgesTarget != null)
                    {
                        BadgeDetails.PlacementTarget = mBadgesTarget;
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
            get => mBadgesLocation;
            set => SetProperty(ref mBadgesLocation, value);
        }

        private readonly ObservableCollection<ImageReference> mBadgeImages = new();

        public IReadOnlyList<ImageReference> BadgeImages => mBadgeImages;

        private void CollectBadgeImages(Location? location)
        {
            mBadgeImages.Clear();

            LocationCopy? copy = TrackerCopies.LocationFor(location);
            if (copy != null)
            {
                var items = new HashSet<ItemCopy>();
                foreach (SectionCopy s in copy.Sections)
                {
                    if (s.CapturedItem != null)
                        items.Add(s.CapturedItem);
                }

                foreach (NoteCopy note in copy.NoteTakingSite?.Notes ?? Array.Empty<NoteCopy>())
                {
                    if (note.Items != null)
                    {
                        foreach (ITrackableItem item in note.Items)
                        {
                            ItemCopy? itemCopy = TrackerCopies.ItemFor(item);
                            if (itemCopy != null)
                                items.Add(itemCopy);
                        }
                    }
                }

                foreach (ItemCopy item in items)
                {
                    if (item.PotentialIcon != null)
                        mBadgeImages.Add(item.PotentialIcon);
                }
            }
        }

        private Control? FindDataContextRoot(Control? element)
        {
            if (element != null)
            {
                object? context = element.DataContext;
                while (element.Parent is Control parent && parent.DataContext == context)
                    element = parent;
            }
            return element;
        }

        #endregion

        public bool UseVerticalOrientation => Bounds.Height > Bounds.Width;

        public Avalonia.Layout.Orientation EffectiveMapOrientation
        {
            get
            {
                if (DataContext is MapPanelCopy mapPanel)
                {
                    return mapPanel.Orientation switch
                    {
                        MapPanel.MapOrientation.Vertical => Avalonia.Layout.Orientation.Vertical,
                        MapPanel.MapOrientation.Horizontal => Avalonia.Layout.Orientation.Horizontal,
                        MapPanel.MapOrientation.Auto => UseVerticalOrientation
                            ? Avalonia.Layout.Orientation.Vertical
                            : Avalonia.Layout.Orientation.Horizontal,
                        _ => Avalonia.Layout.Orientation.Horizontal
                    };
                }
                return Avalonia.Layout.Orientation.Horizontal;
            }
        }

        public bool IsShiftPressed
        {
            get
            {
                return mShiftKeyDown && IsPointerOver;
            }
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            NotifyPropertyChanged(nameof(IsShiftPressed));

            var element = e.Source as Control;
            if (element != null)
            {
                MapLocation? data = element.DataContext as MapLocation;
                if (data != null)
                {
                    if (data.Location != BadgesLocation || BadgesTarget == null)
                    {
                        CollectBadgeImages(data.Location);

                        if (mBadgeImages.Count > 0)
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
                    MapLocation? data = element.DataContext as MapLocation;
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
                    MapLocation? data = element.DataContext as MapLocation;
                    if (data != null)
                    {
                        if (!mShiftKeyDown)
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
            if (ml?.Location == null) return;
            BadgeDetails.IsOpen = false;
            mDetailsLocation = ml.Location;
            mDetailsTarget = mapView;
            LocationDetailsContent.DataContext = ml.Location;
            LocationDetails.PlacementTarget = mapView;
            LocationDetails.PlacementRect = pinRect;
            LocationDetails.IsOpen = true;
        }

        public void ShowBadgesFor(MapLocation ml, Control mapView, Rect pinRect)
        {
            if (ml?.Location == null) { HideBadges(); return; }
            if (ReferenceEquals(ml.Location, mBadgesLocation) && BadgeDetails.IsOpen) return;

            CollectBadgeImages(ml.Location);
            if (mBadgeImages.Count > 0)
            {
                mBadgesLocation = ml.Location;
                mBadgesTarget = mapView;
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
            mBadgesLocation = null;
            mBadgesTarget = null;
            BadgeDetails.IsOpen = false;
        }

        public void ClearLocationRequested(MapLocation ml)
        {
            LocationCopy? location = TrackerCopies.MapLocationFor(ml)?.Location;
            if (location == null || mShiftKeyDown) { return; }

            location.ClearAll();
        }

        public void PinLocationRequested(MapLocation ml)
        {
            LocationCopy? location = TrackerCopies.MapLocationFor(ml)?.Location;
            if (location == null) { return; }

            location.Pinned = true;
            LocationDetails.IsOpen = false;
        }

        private void LocationMapControl_DoubleTapped(object? sender, TappedEventArgs e)
        {
            var element = e.Source as Control;
            MapLocation? data = element?.DataContext as MapLocation;
            if (data?.Location != null)
            {
                data.Location.Pinned = true;
                LocationDetails.IsOpen = false;
                e.Handled = true;
            }
        }
    }
}
