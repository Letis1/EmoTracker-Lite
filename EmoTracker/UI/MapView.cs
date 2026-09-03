using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Rendering;
using Avalonia.VisualTree;
using EmoTracker.Data;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Settings;
using EmoTracker.UI.Converters;
using Thickness = Avalonia.Thickness;
using Location = EmoTracker.Data.Locations.Location;

namespace EmoTracker.UI
{
    /// <summary>
    /// Custom-drawn replacement for the inner per-location <c>ItemsControl</c> of
    /// <see cref="LocationMapControl"/> (the XAML closure measured as ~27% of the
    /// orientation/tab freeze).
    ///
    /// The old template realized, PER map location, a <c>Grid</c> + <c>Border</c> +
    /// <c>Viewbox</c> + note <c>Border</c> + <c>TextBlock</c> + a nested
    /// <c>ItemsControl</c> of badges, plus a NINE-source <c>MultiBinding</c> for
    /// visibility. A 150-pin map produced ~1200 controls and ~2000 reflection
    /// bindings, all destroyed and rebuilt on every orientation/tab change — the
    /// dominant remaining source of node-churn (GC + compositor lock + weak-event
    /// identity hashing) in the freeze.
    ///
    /// This control is ONE <see cref="Control"/> with no child controls. Its
    /// DataContext is the <see cref="Map"/>; it draws every pin (accessibility-color
    /// fill, border, note indicator) directly in <see cref="Render"/>, hit-tests by
    /// arithmetic, and reuses the existing <see cref="MapLocationVisibilityConverter"/>
    /// for the per-pin visibility decision. Interaction is delegated up to the owning
    /// <see cref="LocationMapControl"/> (popups live there).
    ///
    /// NOTE (stage 1): on-map badge icons are not yet drawn here.
    /// </summary>
    public class MapView : Control, ICustomHitTest
    {
        static readonly IBrush sBorderBrush = new SolidColorBrush(Color.FromRgb(0x21, 0x21, 0x21));
        static readonly IBrush sNoteBackground = Brushes.Black;
        static readonly FontFamily sFontAwesome =
            new FontFamily("avares://EmoTracker/Resources/Fonts#Font Awesome 5 Free Solid");
        static readonly Typeface sNoteTypeface = new Typeface(sFontAwesome);

        Map mMap;

        // Per-location subscriptions. We observe the model directly and invalidate,
        // instead of standing up the old 9-source MultiBinding per pin.
        readonly List<MapLocation> mLocations = new List<MapLocation>();
        readonly Dictionary<MapLocation, Location> mHookedLocations =
            new Dictionary<MapLocation, Location>();

        // Cached pin geometry for hit-testing, rebuilt on each Render.
        readonly List<(MapLocation Loc, Rect Rect)> mHitRects = new List<(MapLocation, Rect)>();

        // On-pin badge images resolve asynchronously, so we observe each one and
        // redraw when its ResolvedImage arrives (mirrors the pin-icon subscription
        // pattern; the old badge ItemsControl got this via {Binding Image.ResolvedImage}).
        readonly HashSet<EmoTracker.Data.Media.ImageReference> mBadgeImageSubs =
            new HashSet<EmoTracker.Data.Media.ImageReference>();

        public MapView()
        {
            ClipToBounds = false;
            DoubleTapped += OnDoubleTappedPin;
        }

        // Capture pointer events across the whole map area (not just over pins) so
        // we receive moves both onto AND off a pin — needed to hide the hover badge
        // popup when the pointer leaves a pin. A bare Control has no Background to
        // make it hit-testable, so we opt in explicitly here.
        public bool HitTest(Point point) => new Rect(Bounds.Size).Contains(point);

        LocationMapControl Owner => this.GetVisualAncestors().OfType<LocationMapControl>().FirstOrDefault();

        protected override void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);
            Attach(DataContext as Map);
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            ApplicationSettings.Instance.PropertyChanged += OnSettingsChanged;
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnDetachedFromVisualTree(e);
            ApplicationSettings.Instance.PropertyChanged -= OnSettingsChanged;
            Detach();
        }

        void Attach(Map map)
        {
            if (ReferenceEquals(map, mMap)) return;
            Detach();
            mMap = map;
            if (mMap != null)
            {
                mMap.PropertyChanged += OnMapChanged;
                if (mMap.Image != null) mMap.Image.PropertyChanged += OnImageChanged;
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
                if (mMap.Image != null) mMap.Image.PropertyChanged -= OnImageChanged;
            }
            UnhookLocations();
            mMap = null;
        }

        void HookLocations()
        {
            UnhookLocations();
            if (mMap == null) return;
            foreach (MapLocation ml in mMap.Locations)
            {
                if (ml == null) continue;
                mLocations.Add(ml);
                ml.PropertyChanged += OnLocationModelChanged;
                Location loc = ml.Location;
                mHookedLocations[ml] = loc;
                if (loc != null)
                {
                    loc.PropertyChanged += OnLocationChanged;
                    if (loc.NoteTakingSite != null) loc.NoteTakingSite.PropertyChanged += OnLocationChanged;
                    if (loc.BadgeItems is INotifyCollectionChanged ncc) ncc.CollectionChanged += OnBadgesChanged;
                }
            }
            ResyncBadgeImageSubs();
            LayoutRebuildDiagnostics.NoteHookPass(mLocations.Count);
        }

        // Subscribe to the ResolvedImage notification of every current badge image
        // across all locations; drop subscriptions for images no longer present.
        void ResyncBadgeImageSubs()
        {
            var current = new HashSet<EmoTracker.Data.Media.ImageReference>();
            foreach (MapLocation ml in mLocations)
            {
                var badges = ml.Location?.BadgeItems;
                if (badges == null) continue;
                foreach (BadgeEntry be in badges)
                    if (be?.Image != null) current.Add(be.Image);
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
            foreach (MapLocation ml in mLocations)
            {
                ml.PropertyChanged -= OnLocationModelChanged;
                if (mHookedLocations.TryGetValue(ml, out Location loc) && loc != null)
                {
                    loc.PropertyChanged -= OnLocationChanged;
                    if (loc.NoteTakingSite != null) loc.NoteTakingSite.PropertyChanged -= OnLocationChanged;
                    if (loc.BadgeItems is INotifyCollectionChanged ncc) ncc.CollectionChanged -= OnBadgesChanged;
                }
            }
            mLocations.Clear();
            mHookedLocations.Clear();
            foreach (var img in mBadgeImageSubs) img.PropertyChanged -= OnBadgeImageChanged;
            mBadgeImageSubs.Clear();
        }

        void OnSettingsChanged(object sender, PropertyChangedEventArgs e) => InvalidateVisual();
        void OnBadgesChanged(object sender, NotifyCollectionChangedEventArgs e) { ResyncBadgeImageSubs(); InvalidateVisual(); }
        void OnImageChanged(object sender, PropertyChangedEventArgs e) { InvalidateMeasure(); InvalidateVisual(); }
        void OnMapChanged(object sender, PropertyChangedEventArgs e) { HookLocations(); InvalidateMeasure(); InvalidateVisual(); }
        void OnLocationChanged(object sender, PropertyChangedEventArgs e) => InvalidateVisual();

        void OnLocationModelChanged(object sender, PropertyChangedEventArgs e)
        {
            // Re-point the Location subscription if a pin swapped its target.
            if (sender is MapLocation ml && mHookedLocations.TryGetValue(ml, out Location prev))
            {
                Location now = ml.Location;
                if (!ReferenceEquals(now, prev))
                {
                    if (prev != null)
                    {
                        prev.PropertyChanged -= OnLocationChanged;
                        if (prev.NoteTakingSite != null) prev.NoteTakingSite.PropertyChanged -= OnLocationChanged;
                        if (prev.BadgeItems is INotifyCollectionChanged pncc) pncc.CollectionChanged -= OnBadgesChanged;
                    }
                    if (now != null)
                    {
                        now.PropertyChanged += OnLocationChanged;
                        if (now.NoteTakingSite != null) now.NoteTakingSite.PropertyChanged += OnLocationChanged;
                        if (now.BadgeItems is INotifyCollectionChanged nncc) nncc.CollectionChanged += OnBadgesChanged;
                    }
                    mHookedLocations[ml] = now;
                    ResyncBadgeImageSubs();
                }
            }
            InvalidateMeasure(); // X/Y/Size may have changed
            InvalidateVisual();
        }

        static object ImageOf(EmoTracker.Data.Media.ImageReference r) => r?.ResolvedImage;

        Size MapImageSize()
        {
            if (mMap?.Image != null && ImageOf(mMap.Image) is IImage img)
                return img.Size;
            return default;
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            // Match the old Canvas, which was sized to the map image's pixel size.
            return MapImageSize();
        }

        bool IsLocationVisible(MapLocation ml)
        {
            Location loc = ml.Location;
            var values = new object[]
            {
                ml.ForceVisible,
                ml.ForceInvisible,
                loc?.HasVisibleSections ?? false,
                loc?.AccessibilityLevel ?? AccessibilityLevel.None,
                loc?.HasAvailableItems ?? false,
                loc?.BadgeItems?.Count ?? 0,
                loc?.NoteTakingSite?.Empty ?? true,
                ApplicationSettings.Instance.DisplayAllLocations,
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

            foreach (MapLocation ml in mLocations)
            {
                if (!IsLocationVisible(ml)) continue;

                double size = ml.Size;
                if (size <= 0) continue;
                var rect = new Rect(ml.X - size / 2.0, ml.Y - size / 2.0, size, size);
                mHitRects.Add((ml, rect));

                IBrush fill = AccessibilityBrush(ml.Location?.AccessibilityLevel ?? AccessibilityLevel.None);
                double bt = ml.BorderThickness;
                var pen = bt > 0 ? BorderPen(bt) : null;
                // Border is drawn centred on the inset edge so the stroke stays
                // within the pin bounds (matching Avalonia's inside-bounds border).
                var inner = bt > 0 ? rect.Deflate(bt / 2.0) : rect;
                context.DrawRectangle(fill, pen, inner);

                if (ml.Location?.NoteTakingSite != null && !ml.Location.NoteTakingSite.Empty)
                    DrawNoteIndicator(context, rect, ml.NoteIndicatorSize);

                DrawBadges(context, ml);
            }
        }

        // Captured-item icons drawn ON the blip. Mirrors the old badge ItemsControl:
        // its host was offset from the pin centre by BadgeMargin (VAlign/HAlign Top/Left),
        // each badge a BadgeSize-square image translated by the entry's (OffsetX, OffsetY).
        // Hidden entirely when BadgeSize == 0 (old NonZeroToBool on the host).
        void DrawBadges(DrawingContext context, MapLocation ml)
        {
            double badgeSize = ml.BadgeSize;
            if (badgeSize <= 0) return;
            var badges = ml.Location?.BadgeItems;
            if (badges == null) return;

            var bm = ml.BadgeMargin; // EmoTracker.Data.Media.Thickness
            foreach (BadgeEntry be in badges)
            {
                if (be?.Image?.ResolvedImage is IImage img)
                {
                    var brect = new Rect(
                        ml.X + bm.Left + be.OffsetX,
                        ml.Y + bm.Top + be.OffsetY,
                        badgeSize, badgeSize);
                    context.DrawImage(img, brect);
                }
            }
        }

        // Render allocations are per pin per frame, so pens and shaped text are
        // cached by the only inputs that vary.
        static readonly Dictionary<double, IPen> sPenCache = new Dictionary<double, IPen>();

        static IPen BorderPen(double thickness)
        {
            if (sPenCache.TryGetValue(thickness, out IPen cached)) return cached;
            var pen = new ImmutablePen(sBorderBrush.ToImmutable(), thickness);
            if (sPenCache.Count < 64)
                sPenCache[thickness] = pen;
            return pen;
        }

        static readonly Dictionary<AccessibilityLevel, IBrush> sBrushCache =
            new Dictionary<AccessibilityLevel, IBrush>();

        static IBrush AccessibilityBrush(AccessibilityLevel level)
        {
            // Reuse the converter's colour mapping but cache the parsed brush.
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
                "", CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                sNoteTypeface, size, foreground);
            if (sNoteGlyphCache.Count < 64)
                sNoteGlyphCache[key] = ft;
            return ft;
        }

        void DrawNoteIndicator(DrawingContext context, Rect pinRect, double nis)
        {
            if (nis <= 0) return;
            // Centred on the pin's top-right corner (old Viewbox aligned top-right
            // with a -nis/2 margin pulling it half-out over the corner).
            var box = new Rect(pinRect.Right - nis / 2.0, pinRect.Top - nis / 2.0, nis, nis);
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

        // -------- Interaction (delegated to the owning LocationMapControl) --------

        MapLocation HitLocation(Point p)
        {
            // Iterate in reverse so the topmost-drawn pin wins on overlap.
            for (int i = mHitRects.Count - 1; i >= 0; i--)
                if (mHitRects[i].Rect.Contains(p)) return mHitRects[i].Loc;
            return null;
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            LocationMapControl owner = Owner;
            if (owner == null) return;
            MapLocation hit = HitLocation(e.GetPosition(this));
            if (hit != null)
                owner.ShowBadgesFor(hit, this, PinRectFor(hit));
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
            MapLocation hit = HitLocation(e.GetPosition(this));
            if (hit == null) return;

            if (props.IsLeftButtonPressed)
            {
                owner.OpenDetailsFor(hit, this, PinRectFor(hit));
                e.Handled = true;
            }
            else if (props.IsRightButtonPressed)
            {
                owner.ClearLocationRequested(hit);
                e.Handled = true;
            }
        }

        void OnDoubleTappedPin(object sender, TappedEventArgs e)
        {
            LocationMapControl owner = Owner;
            if (owner == null) return;
            MapLocation hit = HitLocation(e.GetPosition(this));
            if (hit != null)
            {
                owner.PinLocationRequested(hit);
                e.Handled = true;
            }
        }

        Rect PinRectFor(MapLocation ml)
        {
            double size = ml.Size;
            return new Rect(ml.X - size / 2.0, ml.Y - size / 2.0, size, size);
        }
    }
}
