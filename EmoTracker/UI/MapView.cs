using EmoTracker.Data.Locations;
using EmoTracker.Data.Media;
using EmoTracker.Data.Settings;
using EmoTracker.UI.Converters;
using EmoTracker.UI.Copies;
using EmoTracker.UI.Media;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Rendering;
using Avalonia.VisualTree;

namespace EmoTracker.UI;

public class MapView : Control, ICustomHitTest
{
    static readonly IBrush BorderBrush = new SolidColorBrush(Color.FromRgb(0x21, 0x21, 0x21));
    static readonly IBrush NoteBackground = Brushes.Black;

    static readonly FontFamily FontAwesome =
        new FontFamily("avares://EmoTrackerLite/Resources/Fonts#Font Awesome 5 Free Solid");

    static readonly Typeface NoteTypeface = new Typeface(FontAwesome);

    MapCopy _map;
    ImageReference _hookedMapImage;
    SettingsCopy _settings;

    readonly List<MapLocationCopy> _locations = [];

    readonly Dictionary<MapLocationCopy, LocationCopy> _hookedLocations =
        [];

    readonly List<(MapLocationCopy Loc, Rect Rect)> _hitRects = [];

    readonly HashSet<ImageReference> _badgeImageSubs =
        [];

    DeviceGrid _renderedGrid;
    bool _hasRenderedGrid;

    public MapView()
    {
        ClipToBounds = false;
        DoubleTapped += OnDoubleTappedPin;
    }

    public bool HitTest(Point point)
    {
        return new Rect(Bounds.Size).Contains(point);
    }

    LocationMapControl Owner => this.GetVisualAncestors().OfType<LocationMapControl>().FirstOrDefault();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Attach(DataContext as MapCopy);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        LayoutUpdated += OnLayoutUpdated;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        LayoutUpdated -= OnLayoutUpdated;
        _hasRenderedGrid = false;
        Detach();
    }

    void OnLayoutUpdated(object sender, EventArgs e)
    {
        if (!_hasRenderedGrid) { return; }

        // Render output is cached in local coordinates. If a Viewbox or an ancestor
        // layout transform settles at a different scale after that render, the cached
        // pixel-snapped rectangles are no longer aligned with the device grid.
        var current = DeviceGrid.For(this);
        if (current.NearlyEquals(_renderedGrid)) { return; }

        _hasRenderedGrid = false;
        InvalidateVisual();
    }

    void Attach(MapCopy map)
    {
        if (ReferenceEquals(map, _map)) { return; }

        Detach();
        _map = map;
        if (_map != null)
        {
            _map.PropertyChanged += OnMapChanged;
            _settings = TrackerCopies.SettingsFor(_map.Model.OwnerState);
            _settings?.PropertyChanged += OnSettingsChanged;

            HookMapImage();
            HookLocations();
        }

        InvalidateMeasure();
        InvalidateVisual();
    }

    void Detach()
    {
        _map?.PropertyChanged -= OnMapChanged;

        _settings?.PropertyChanged -= OnSettingsChanged;

        _settings = null;
        _hookedMapImage?.PropertyChanged -= OnImageChanged;

        _hookedMapImage = null;
        UnhookLocations();
        _map = null;
    }

    void HookMapImage()
    {
        if (ReferenceEquals(_hookedMapImage, _map?.Image)) { return; }

        _hookedMapImage?.PropertyChanged -= OnImageChanged;

        _hookedMapImage = _map?.Image;
        _hookedMapImage?.PropertyChanged += OnImageChanged;
    }

    void HookLocations()
    {
        UnhookLocations();
        if (_map == null) { return; }

        foreach (var ml in _map.Locations)
        {
            _locations.Add(ml);
            ml.PropertyChanged += OnLocationModelChanged;
            var loc = ml.Location;
            _hookedLocations[ml] = loc;
            loc?.PropertyChanged += OnLocationChanged;
        }

        ResyncBadgeImageSubs();
        LayoutRebuildDiagnostics.NoteHookPass(_locations.Count);
    }

    void ResyncBadgeImageSubs()
    {
        var current = new HashSet<ImageReference>();
        foreach (var ml in _locations)
        {
            var badges = ml.Location?.BadgeItems;
            if (badges == null) { continue; }

            foreach (var be in badges)
            {
                if (be.Image != null)
                {
                    current.Add(be.Image);
                }
            }
        }

        foreach (var img in _badgeImageSubs)
        {
            if (!current.Contains(img))
            {
                img.PropertyChanged -= OnBadgeImageChanged;
            }
        }

        foreach (var img in current)
        {
            if (_badgeImageSubs.Add(img))
            {
                img.PropertyChanged += OnBadgeImageChanged;
            }
        }

        _badgeImageSubs.IntersectWith(current);
    }

    void OnBadgeImageChanged(object sender, PropertyChangedEventArgs e)
    {
        InvalidateVisual();
    }

    void UnhookLocations()
    {
        foreach (var ml in _locations)
        {
            ml.PropertyChanged -= OnLocationModelChanged;
            if (_hookedLocations.TryGetValue(ml, out var loc) && loc != null)
            {
                loc.PropertyChanged -= OnLocationChanged;
            }
        }

        _locations.Clear();
        _hookedLocations.Clear();
        foreach (var img in _badgeImageSubs)
        {
            img.PropertyChanged -= OnBadgeImageChanged;
        }

        _badgeImageSubs.Clear();
    }

    void OnSettingsChanged(object sender, PropertyChangedEventArgs e)
    {
        InvalidateVisual();
    }

    void OnImageChanged(object sender, PropertyChangedEventArgs e)
    {
        InvalidateMeasure();
        InvalidateVisual();
    }

    void OnMapChanged(object sender, PropertyChangedEventArgs e)
    {
        HookMapImage();
        HookLocations();
        InvalidateMeasure();
        InvalidateVisual();
    }

    void OnLocationChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LocationCopy.BadgeItems))
        {
            ResyncBadgeImageSubs();
        }

        InvalidateVisual();
    }

    void OnLocationModelChanged(object sender, PropertyChangedEventArgs e)
    {
        if (sender is MapLocationCopy ml && _hookedLocations.TryGetValue(ml, out var prev))
        {
            var now = ml.Location;
            if (!ReferenceEquals(now, prev))
            {
                prev?.PropertyChanged -= OnLocationChanged;

                now?.PropertyChanged += OnLocationChanged;

                _hookedLocations[ml] = now;
                ResyncBadgeImageSubs();
            }
        }

        InvalidateMeasure();
        InvalidateVisual();
    }

    static object ImageOf(ImageReference r)
    {
        return r?.ResolvedImage;
    }

    Size MapImageSize()
    {
        return _map?.Image != null && ImageOf(_map.Image) is IImage img ? img.Size : default;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        return MapImageSize();
    }

    bool IsLocationVisible(MapLocationCopy ml)
    {
        var loc = ml.Location;
        var values = new object[]
        {
            ml.ForceVisible,
            ml.ForceInvisible,
            loc?.HasVisibleSections ?? false,
            loc?.AccessibilityLevel ?? AccessibilityLevel.None,
            loc?.HasAvailableItems ?? false,
            loc?.BadgeItems.Count ?? 0,
            loc?.NotesEmpty ?? true,
            _settings?.DisplayAllLocations ?? false,
            Owner?.IsShiftPressed ?? false,
        };
        return MapLocationVisibilityConverter.Instance.Convert(
            values, typeof(bool), null, CultureInfo.CurrentCulture) is true;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        _hitRects.Clear();
        if (_map == null) { return; }

        // A pin border drawn antialiased spreads across two device pixels whenever the
        // pin lands off the pixel grid, which reads as a thicker, off-centre outline.
        using var aliased = context.PushRenderOptions(
            new RenderOptions { EdgeMode = EdgeMode.Aliased });

        var grid = DeviceGrid.For(this);
        _renderedGrid = grid;
        _hasRenderedGrid = true;

        foreach (var ml in _locations)
        {
            if (!IsLocationVisible(ml)) { continue; }

            var size = ml.Size;
            if (size <= 0) { continue; }

            var rect = new Rect(ml.X - size / 2.0, ml.Y - size / 2.0, size, size);
            _hitRects.Add((ml, rect));

            var fill = AccessibilityBrush(ml.Location?.AccessibilityLevel ?? AccessibilityLevel.None);
            var snapped = grid.SnapSquare(rect);
            if (ml.BorderThickness > 0)
            {
                // Filled rectangles avoid the asymmetric pixel distribution of an
                // aliased pen centred on a device-pixel boundary.
                context.DrawRectangle(BorderBrush, null, snapped);
                var inner = grid.Inset(snapped, ml.BorderThickness);
                if (inner.Width > 0 && inner.Height > 0)
                {
                    context.DrawRectangle(fill, null, inner);
                }
            }
            else
            {
                context.DrawRectangle(fill, null, snapped);
            }

            if (ml.Location != null && !ml.Location.NotesEmpty)
            {
                DrawNoteIndicator(context, rect, ml.NoteIndicatorSize);
            }

            DrawBadges(context, ml);
        }
    }

    void DrawBadges(DrawingContext context, MapLocationCopy ml)
    {
        var badgeSize = ml.BadgeSize;
        if (badgeSize <= 0) { return; }

        var badges = ml.Location?.BadgeItems;
        if (badges == null) { return; }

        var bm = ml.BadgeMargin;
        var deviceScale = PixelArt.DeviceScale(this);
        foreach (var be in badges)
        {
            if (be.Image?.ResolvedImage is IImage img)
            {
                var brect = new Rect(
                    ml.X + bm.Left + be.OffsetX,
                    ml.Y + bm.Top + be.OffsetY,
                    badgeSize, badgeSize);
                PixelArt.Draw(context, img, new Rect(img.Size), brect, deviceScale);
            }
        }
    }

    // Maps the control's coordinates onto whole device pixels. Rounding each edge of a
    // pin independently is what leaves the border a pixel wider on one side.
    readonly struct DeviceGrid
    {
        readonly double _scaleX, _scaleY, _offsetX, _offsetY;
        readonly bool _valid;

        DeviceGrid(double scaleX, double scaleY, double offsetX, double offsetY)
        {
            _scaleX = scaleX;
            _scaleY = scaleY;
            _offsetX = offsetX;
            _offsetY = offsetY;
            _valid = scaleX > 0 && scaleY > 0
                                && !double.IsNaN(scaleX) && !double.IsNaN(scaleY)
                                && !double.IsNaN(offsetX) && !double.IsNaN(offsetY);
        }

        public static DeviceGrid For(Visual visual)
        {
            var root = TopLevel.GetTopLevel(visual);
            if (root == null) { return default; }

            var transform = visual.TransformToVisual(root);
            if (!transform.HasValue) { return default; }

            var m = transform.Value;
            var dpi = root.RenderScaling;
            return new DeviceGrid(m.M11 * dpi, m.M22 * dpi, m.M31 * dpi, m.M32 * dpi);
        }

        public bool NearlyEquals(DeviceGrid other)
        {
            if (_valid != other._valid) { return false; }

            if (!_valid) { return true; }

            const double epsilon = 0.000001;
            return Math.Abs(_scaleX - other._scaleX) < epsilon
                   && Math.Abs(_scaleY - other._scaleY) < epsilon
                   && Math.Abs(_offsetX - other._offsetX) < epsilon
                   && Math.Abs(_offsetY - other._offsetY) < epsilon;
        }

        public Rect SnapSquare(Rect rect)
        {
            if (!_valid) { return rect; }

            var left = Math.Round(rect.X * _scaleX + _offsetX);
            var top = Math.Round(rect.Y * _scaleY + _offsetY);

            // A Viewbox and the outer layout zoom can leave the effective X and Y
            // scales fractionally different. Rounding their extents independently can
            // therefore turn a square into an N x (N + 1) device-pixel rectangle.
            // Choose one pixel extent for both axes, then map that square back into the
            // control's coordinate space.
            var averageScale = (_scaleX + _scaleY) / 2.0;
            var deviceSize = Math.Max(1.0, Math.Round(rect.Width * averageScale));

            return new Rect(
                (left - _offsetX) / _scaleX,
                (top - _offsetY) / _scaleY,
                deviceSize / _scaleX,
                deviceSize / _scaleY);
        }

        public Rect Inset(Rect rect, double thickness)
        {
            if (thickness <= 0) { return rect; }

            if (!_valid) { return rect.Deflate(thickness); }

            var averageScale = (_scaleX + _scaleY) / 2.0;
            var deviceSize = Math.Max(1.0, Math.Round(rect.Width * _scaleX));
            var deviceInset = Math.Min(
                Math.Floor(deviceSize / 2.0),
                Math.Max(1.0, Math.Round(thickness * averageScale)));

            var innerDeviceSize = deviceSize - 2.0 * deviceInset;
            return new Rect(
                rect.X + deviceInset / _scaleX,
                rect.Y + deviceInset / _scaleY,
                innerDeviceSize / _scaleX,
                innerDeviceSize / _scaleY);
        }
    }

    static readonly Dictionary<AccessibilityLevel, IBrush> BrushCache =
        [];

    static IBrush AccessibilityBrush(AccessibilityLevel level)
    {
        if (BrushCache.TryGetValue(level, out var cached)) { return cached; }

        var brush = AccessibilityLevelToBrushConverter.Instance.Convert(
                        level, typeof(IBrush), null, CultureInfo.CurrentCulture) as IBrush
                    ?? new SolidColorBrush(Color.FromRgb(0x33, 0x33, 0x33));
        BrushCache[level] = brush;
        return brush;
    }

    static readonly Dictionary<(double, IBrush), FormattedText> NoteGlyphCache =
        [];

    static FormattedText NoteGlyph(double size, IBrush foreground)
    {
        var key = (size, foreground);
        if (NoteGlyphCache.TryGetValue(key, out var cached)) { return cached; }

        var ft = new FormattedText(
            "", CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            NoteTypeface, size, foreground);
        if (NoteGlyphCache.Count < 64)
        {
            NoteGlyphCache[key] = ft;
        }

        return ft;
    }

    void DrawNoteIndicator(DrawingContext context, Rect pinRect, double nis)
    {
        if (nis <= 0) { return; }

        var box = new Rect(pinRect.Right - nis / 2.0, pinRect.Top - nis / 2.0, nis, nis);
        using (context.PushRenderOptions(new RenderOptions { EdgeMode = EdgeMode.Antialias }))
        {
            context.DrawRectangle(NoteBackground, null, new RoundedRect(box, 2));
        }

        var foreground = NoteForeground();
        var ft = NoteGlyph(nis * 0.7, foreground);
        var origin = new Point(
            box.Center.X - ft.Width / 2.0,
            box.Center.Y - ft.Height / 2.0);
        context.DrawText(ft, origin);
    }

    static IBrush NoteForeground()
    {
        try { return SolidColorBrush.Parse(ApplicationColors.Instance.StatusGenericActive); }
        catch { return Brushes.White; }
    }

    MapLocationCopy HitLocation(Point p)
    {
        for (var i = _hitRects.Count - 1; i >= 0; i--)
        {
            if (_hitRects[i].Rect.Contains(p))
            {
                return _hitRects[i].Loc;
            }
        }

        return null;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var owner = Owner;
        if (owner == null) { return; }

        var hit = HitLocation(e.GetPosition(this));
        if (hit != null)
        {
            owner.ShowBadgesFor(hit.Model, this, PinRectFor(hit));
        }
        else
        {
            owner.HideBadges();
        }

        e.Handled = true;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var owner = Owner;
        if (owner == null) { return; }

        var props = e.GetCurrentPoint(this).Properties;
        var hit = HitLocation(e.GetPosition(this));
        if (hit == null) { return; }

        if (props.IsLeftButtonPressed)
        {
            owner.OpenDetailsFor(hit.Model, this, PinRectFor(hit));
            e.Handled = true;
        }
        else if (props.IsRightButtonPressed)
        {
            owner.ClearLocationRequested(hit.Model);
            e.Handled = true;
        }
    }

    void OnDoubleTappedPin(object sender, TappedEventArgs e)
    {
        var owner = Owner;
        if (owner == null) { return; }

        var hit = HitLocation(e.GetPosition(this));
        if (hit != null)
        {
            owner.PinLocationRequested(hit.Model);
            e.Handled = true;
        }
    }

    Rect PinRectFor(MapLocationCopy ml)
    {
        var size = ml.Size;
        return new Rect(ml.X - size / 2.0, ml.Y - size / 2.0, size, size);
    }
}
