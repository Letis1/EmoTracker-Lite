using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Rendering;
using Avalonia.VisualTree;
using EmoTracker.Data;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Media;
using EmoTracker.Data.Settings;
using EmoTracker.UI.Converters;
using EmoTracker.UI.Media;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;

namespace EmoTracker.UI
{
    public class MapView : Control, ICustomHitTest
    {
        static readonly IBrush sBorderBrush = new SolidColorBrush(Color.FromRgb(0x21, 0x21, 0x21));
        static readonly IBrush sNoteBackground = Brushes.Black;
        static readonly FontFamily sFontAwesome =
            new FontFamily("avares://EmoTrackerLite/Resources/Fonts#Font Awesome 5 Free Solid");
        static readonly Typeface sNoteTypeface = new Typeface(sFontAwesome);

        MapCopy mMap;
        ImageReference _hookedMapImage;
        SettingsCopy _settings;

        readonly List<MapLocationCopy> mLocations = new List<MapLocationCopy>();
        readonly Dictionary<MapLocationCopy, LocationCopy> mHookedLocations =
            new Dictionary<MapLocationCopy, LocationCopy>();

        readonly List<(MapLocationCopy Loc, Rect Rect)> mHitRects = new List<(MapLocationCopy, Rect)>();

        readonly HashSet<ImageReference> mBadgeImageSubs =
            new HashSet<ImageReference>();

        DeviceGrid _renderedGrid;
        bool _hasRenderedGrid;

        public MapView()
        {
            ClipToBounds = false;
            DoubleTapped += OnDoubleTappedPin;
        }

        public bool HitTest(Point point) => new Rect(Bounds.Size).Contains(point);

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
            DeviceGrid current = DeviceGrid.For(this);
            if (current.NearlyEquals(_renderedGrid)) { return; }
            _hasRenderedGrid = false;
            InvalidateVisual();
        }

        void Attach(MapCopy map)
        {
            if (ReferenceEquals(map, mMap)) return;
            Detach();
            mMap = map;
            if (mMap != null)
            {
                mMap.PropertyChanged += OnMapChanged;
                _settings = TrackerCopies.SettingsFor(mMap.Model.OwnerState);
                if (_settings != null)
                {
                    _settings.PropertyChanged += OnSettingsChanged;
                }
                HookMapImage();
                HookLocations();
            }
            InvalidateMeasure();
            InvalidateVisual();
        }

        void Detach()
        {
            if (mMap != null)
            {
                mMap.PropertyChanged -= OnMapChanged;
            }
            if (_settings != null)
            {
                _settings.PropertyChanged -= OnSettingsChanged;
            }
            _settings = null;
            if (_hookedMapImage != null)
            {
                _hookedMapImage.PropertyChanged -= OnImageChanged;
            }
            _hookedMapImage = null;
            UnhookLocations();
            mMap = null;
        }

        void HookMapImage()
        {
            if (ReferenceEquals(_hookedMapImage, mMap?.Image)) { return; }

            if (_hookedMapImage != null)
            {
                _hookedMapImage.PropertyChanged -= OnImageChanged;
            }
            _hookedMapImage = mMap?.Image;
            if (_hookedMapImage != null)
            {
                _hookedMapImage.PropertyChanged += OnImageChanged;
            }
        }

        void HookLocations()
        {
            UnhookLocations();
            if (mMap == null) return;
            foreach (MapLocationCopy ml in mMap.Locations)
            {
                mLocations.Add(ml);
                ml.PropertyChanged += OnLocationModelChanged;
                LocationCopy loc = ml.Location;
                mHookedLocations[ml] = loc;
                if (loc != null)
                {
                    loc.PropertyChanged += OnLocationChanged;
                }
            }
            ResyncBadgeImageSubs();
            LayoutRebuildDiagnostics.NoteHookPass(mLocations.Count);
        }

        void ResyncBadgeImageSubs()
        {
            var current = new HashSet<ImageReference>();
            foreach (MapLocationCopy ml in mLocations)
            {
                var badges = ml.Location?.BadgeItems;
                if (badges == null) continue;
                foreach (BadgeSnapshot be in badges)
                    if (be.Image != null) current.Add(be.Image);
            }
            foreach (var img in mBadgeImageSubs)
                if (!current.Contains(img)) img.PropertyChanged -= OnBadgeImageChanged;
            foreach (var img in current)
                if (mBadgeImageSubs.Add(img)) img.PropertyChanged += OnBadgeImageChanged;
            mBadgeImageSubs.IntersectWith(current);
        }

        void OnBadgeImageChanged(object sender, PropertyChangedEventArgs e) => InvalidateVisual();

        void UnhookLocations()
        {
            foreach (MapLocationCopy ml in mLocations)
            {
                ml.PropertyChanged -= OnLocationModelChanged;
                if (mHookedLocations.TryGetValue(ml, out LocationCopy loc) && loc != null)
                {
                    loc.PropertyChanged -= OnLocationChanged;
                }
            }
            mLocations.Clear();
            mHookedLocations.Clear();
            foreach (var img in mBadgeImageSubs) img.PropertyChanged -= OnBadgeImageChanged;
            mBadgeImageSubs.Clear();
        }

        void OnSettingsChanged(object sender, PropertyChangedEventArgs e) => InvalidateVisual();
        void OnImageChanged(object sender, PropertyChangedEventArgs e) { InvalidateMeasure(); InvalidateVisual(); }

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
            if (sender is MapLocationCopy ml && mHookedLocations.TryGetValue(ml, out LocationCopy prev))
            {
                LocationCopy now = ml.Location;
                if (!ReferenceEquals(now, prev))
                {
                    if (prev != null)
                    {
                        prev.PropertyChanged -= OnLocationChanged;
                    }
                    if (now != null)
                    {
                        now.PropertyChanged += OnLocationChanged;
                    }
                    mHookedLocations[ml] = now;
                    ResyncBadgeImageSubs();
                }
            }
            InvalidateMeasure();
            InvalidateVisual();
        }

        static object ImageOf(ImageReference r) => r?.ResolvedImage;

        Size MapImageSize()
        {
            if (mMap?.Image != null && ImageOf(mMap.Image) is IImage img)
                return img.Size;
            return default;
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            return MapImageSize();
        }

        bool IsLocationVisible(MapLocationCopy ml)
        {
            LocationCopy loc = ml.Location;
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
            mHitRects.Clear();
            if (mMap == null) return;

            // A pin border drawn antialiased spreads across two device pixels whenever the
            // pin lands off the pixel grid, which reads as a thicker, off-centre outline.
            using var aliased = context.PushRenderOptions(
                new RenderOptions { EdgeMode = EdgeMode.Aliased });

            DeviceGrid grid = DeviceGrid.For(this);
            _renderedGrid = grid;
            _hasRenderedGrid = true;

            foreach (MapLocationCopy ml in mLocations)
            {
                if (!IsLocationVisible(ml)) { continue; }

                double size = ml.Size;
                if (size <= 0) { continue; }
                var rect = new Rect(ml.X - size / 2.0, ml.Y - size / 2.0, size, size);
                mHitRects.Add((ml, rect));

                IBrush fill = AccessibilityBrush(ml.Location?.AccessibilityLevel ?? AccessibilityLevel.None);
                Rect snapped = grid.SnapSquare(rect);
                if (ml.BorderThickness > 0)
                {
                    // Filled rectangles avoid the asymmetric pixel distribution of an
                    // aliased pen centred on a device-pixel boundary.
                    context.DrawRectangle(sBorderBrush, null, snapped);
                    Rect inner = grid.Inset(snapped, ml.BorderThickness);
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
            double badgeSize = ml.BadgeSize;
            if (badgeSize <= 0) return;
            var badges = ml.Location?.BadgeItems;
            if (badges == null) return;

            var bm = ml.BadgeMargin;
            double deviceScale = PixelArt.DeviceScale(this);
            foreach (BadgeSnapshot be in badges)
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
            readonly double mScaleX, mScaleY, mOffsetX, mOffsetY;
            readonly bool mValid;

            DeviceGrid(double scaleX, double scaleY, double offsetX, double offsetY)
            {
                mScaleX = scaleX;
                mScaleY = scaleY;
                mOffsetX = offsetX;
                mOffsetY = offsetY;
                mValid = scaleX > 0 && scaleY > 0
                         && !double.IsNaN(scaleX) && !double.IsNaN(scaleY)
                         && !double.IsNaN(offsetX) && !double.IsNaN(offsetY);
            }

            public static DeviceGrid For(Visual visual)
            {
                TopLevel root = TopLevel.GetTopLevel(visual);
                if (root == null) return default;

                Matrix? transform = visual.TransformToVisual(root);
                if (!transform.HasValue) return default;

                Matrix m = transform.Value;
                double dpi = root.RenderScaling;
                return new DeviceGrid(m.M11 * dpi, m.M22 * dpi, m.M31 * dpi, m.M32 * dpi);
            }

            public bool NearlyEquals(DeviceGrid other)
            {
                if (mValid != other.mValid) { return false; }
                if (!mValid) { return true; }

                const double EPSILON = 0.000001;
                return Math.Abs(mScaleX - other.mScaleX) < EPSILON
                       && Math.Abs(mScaleY - other.mScaleY) < EPSILON
                       && Math.Abs(mOffsetX - other.mOffsetX) < EPSILON
                       && Math.Abs(mOffsetY - other.mOffsetY) < EPSILON;
            }

            public Rect SnapSquare(Rect rect)
            {
                if (!mValid) return rect;

                double left = Math.Round(rect.X * mScaleX + mOffsetX);
                double top = Math.Round(rect.Y * mScaleY + mOffsetY);

                // A Viewbox and the outer layout zoom can leave the effective X and Y
                // scales fractionally different. Rounding their extents independently can
                // therefore turn a square into an N x (N + 1) device-pixel rectangle.
                // Choose one pixel extent for both axes, then map that square back into the
                // control's coordinate space.
                double averageScale = (mScaleX + mScaleY) / 2.0;
                double deviceSize = Math.Max(1.0, Math.Round(rect.Width * averageScale));

                return new Rect(
                    (left - mOffsetX) / mScaleX,
                    (top - mOffsetY) / mScaleY,
                    deviceSize / mScaleX,
                    deviceSize / mScaleY);
            }

            public Rect Inset(Rect rect, double thickness)
            {
                if (thickness <= 0) { return rect; }
                if (!mValid) { return rect.Deflate(thickness); }

                double averageScale = (mScaleX + mScaleY) / 2.0;
                double deviceSize = Math.Max(1.0, Math.Round(rect.Width * mScaleX));
                double deviceInset = Math.Min(
                    Math.Floor(deviceSize / 2.0),
                    Math.Max(1.0, Math.Round(thickness * averageScale)));

                double innerDeviceSize = deviceSize - 2.0 * deviceInset;
                return new Rect(
                    rect.X + deviceInset / mScaleX,
                    rect.Y + deviceInset / mScaleY,
                    innerDeviceSize / mScaleX,
                    innerDeviceSize / mScaleY);
            }
        }

        static readonly Dictionary<AccessibilityLevel, IBrush> sBrushCache =
            new Dictionary<AccessibilityLevel, IBrush>();

        static IBrush AccessibilityBrush(AccessibilityLevel level)
        {
            if (sBrushCache.TryGetValue(level, out IBrush cached)) return cached;
            var brush = AccessibilityLevelToBrushConverter.Instance.Convert(
                level, typeof(IBrush), null, CultureInfo.CurrentCulture) as IBrush
                ?? new SolidColorBrush(Color.FromRgb(0x33, 0x33, 0x33));
            sBrushCache[level] = brush;
            return brush;
        }

        static readonly Dictionary<(double, IBrush), FormattedText> sNoteGlyphCache =
            new Dictionary<(double, IBrush), FormattedText>();

        static FormattedText NoteGlyph(double size, IBrush foreground)
        {
            var key = (size, foreground);
            if (sNoteGlyphCache.TryGetValue(key, out FormattedText cached))
                return cached;
            var ft = new FormattedText(
                "", CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                sNoteTypeface, size, foreground);
            if (sNoteGlyphCache.Count < 64)
                sNoteGlyphCache[key] = ft;
            return ft;
        }

        void DrawNoteIndicator(DrawingContext context, Rect pinRect, double nis)
        {
            if (nis <= 0) return;
            var box = new Rect(pinRect.Right - nis / 2.0, pinRect.Top - nis / 2.0, nis, nis);
            using (context.PushRenderOptions(new RenderOptions { EdgeMode = EdgeMode.Antialias }))
                context.DrawRectangle(sNoteBackground, null, new RoundedRect(box, 2));

            var foreground = NoteForeground();
            FormattedText ft = NoteGlyph(nis * 0.7, foreground);
            var origin = new Point(
                box.Center.X - ft.Width / 2.0,
                box.Center.Y - ft.Height / 2.0);
            context.DrawText(ft, origin);
        }

        static IBrush NoteForeground()
        {
            try { return SolidColorBrush.Parse(ApplicationColors.Instance.Status_Generic_Active); }
            catch { return Brushes.White; }
        }

        MapLocationCopy HitLocation(Point p)
        {
            for (int i = mHitRects.Count - 1; i >= 0; i--)
                if (mHitRects[i].Rect.Contains(p)) return mHitRects[i].Loc;
            return null;
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            LocationMapControl owner = Owner;
            if (owner == null) return;
            MapLocationCopy hit = HitLocation(e.GetPosition(this));
            if (hit != null)
                owner.ShowBadgesFor(hit.Model, this, PinRectFor(hit));
            else
                owner.HideBadges();
            e.Handled = true;
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            LocationMapControl owner = Owner;
            if (owner == null) return;
            var props = e.GetCurrentPoint(this).Properties;
            MapLocationCopy hit = HitLocation(e.GetPosition(this));
            if (hit == null) return;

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
            LocationMapControl owner = Owner;
            if (owner == null) return;
            MapLocationCopy hit = HitLocation(e.GetPosition(this));
            if (hit != null)
            {
                owner.PinLocationRequested(hit.Model);
                e.Handled = true;
            }
        }

        Rect PinRectFor(MapLocationCopy ml)
        {
            double size = ml.Size;
            return new Rect(ml.X - size / 2.0, ml.Y - size / 2.0, size, size);
        }
    }
}
