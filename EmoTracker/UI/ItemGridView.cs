using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Rendering;
using EmoTracker.Data;
using EmoTracker.Data.Items;
using EmoTracker.Data.Media;
using Thickness = Avalonia.Thickness;

namespace EmoTracker.UI
{
    /// <summary>
    /// Custom-drawn replacement for <see cref="ItemGridControl"/>.
    ///
    /// The old control realized one <c>TrackableItemControl</c> (~8 framework
    /// controls + ~10 reflection bindings) per cell, nested under two levels of
    /// non-virtualizing <c>ItemsControl</c>. A single dense grid produced
    /// hundreds of nodes; a tracker with ~500 cells produced thousands, which is
    /// the dominant source of the build/teardown freeze (GC + lock contention +
    /// compositor-visual registration measured at the leaf of the freeze stacks).
    ///
    /// This control is ONE <see cref="Control"/> with no child controls: it draws
    /// every cell's icon + badge directly in <see cref="Render"/> and hit-tests
    /// clicks by arithmetic. An N-cell grid is 1 node, not ~8N. It binds nothing —
    /// it observes the model's <see cref="INotifyPropertyChanged"/> and invalidates.
    ///
    /// DataContext is the <see cref="ItemGrid"/> model (set by the layout's
    /// <c>itemgrid</c> DataTemplate, same as the old control).
    ///
    /// Layout note: rows are centred within the control's ARRANGED width (matching
    /// the old per-row <c>HorizontalAlignment=Center</c> inside a stretched
    /// ItemsControl), so cell geometry depends on <see cref="Visual.Bounds"/> and
    /// is computed on the fly in <see cref="Render"/>/<see cref="HitTest"/> rather
    /// than baked at measure time.
    /// </summary>
    public class ItemGridView : Control, ICustomHitTest
    {
        ItemGrid mGrid;

        // The icon we're currently subscribed to PER item. An item swaps its
        // Icon reference when its state advances, and the new icon resolves its
        // image asynchronously — so we must re-point the subscription on swap or
        // the freshly-advanced cell never gets the "image ready" notification and
        // draws blank until the next unrelated redraw. (The old control got this
        // for free via {Binding Icon.ResolvedImage}'s two-level observation.)
        readonly Dictionary<ITrackableItem, ImageReference> mItemIcons =
            new Dictionary<ITrackableItem, ImageReference>();

        // Row geometry, rebuilt on measure. X positions are RELATIVE to the row's
        // left edge; the per-row horizontal centring offset is applied later
        // against the arranged width.
        readonly List<Row> mRows = new List<Row>();
        double mContentWidth;
        Thickness mOuter;

        sealed class Row
        {
            public double Top;
            public double Width;          // total row width incl. spacing
            public readonly List<Cell> Cells = new List<Cell>();
        }

        struct Cell
        {
            public ITrackableItem Item;
            public double RelX;           // icon left, relative to row left edge
            public double Top;            // icon top (absolute)
            public double W, H;
        }

        public ItemGridView()
        {
            ClipToBounds = false;
        }

        protected override void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);
            Attach(DataContext as ItemGrid);
        }

        void Attach(ItemGrid grid)
        {
            if (ReferenceEquals(grid, mGrid)) return;
            if (mGrid != null) mGrid.PropertyChanged -= OnGridChanged;
            UnhookItems();
            mGrid = grid;
            if (mGrid != null) mGrid.PropertyChanged += OnGridChanged;
            HookItems();
            InvalidateMeasure();
            InvalidateVisual();
        }

        void OnGridChanged(object sender, PropertyChangedEventArgs e)
        {
            HookItems();
            InvalidateMeasure();
            InvalidateVisual();
        }

        void HookItems()
        {
            UnhookItems();
            if (mGrid == null) return;
            foreach (ItemList row in mGrid.Rows)
                foreach (ITrackableItem item in row)
                {
                    if (item == null || mItemIcons.ContainsKey(item)) continue;
                    item.PropertyChanged += OnItemPropertyChanged;
                    ImageReference icon = item.Icon;
                    mItemIcons[item] = icon;
                    if (icon != null) icon.PropertyChanged += OnIconChanged;
                }
            LayoutRebuildDiagnostics.NoteHookPass(mItemIcons.Count);
        }

        void UnhookItems()
        {
            foreach (var kv in mItemIcons)
            {
                kv.Key.PropertyChanged -= OnItemPropertyChanged;
                if (kv.Value != null) kv.Value.PropertyChanged -= OnIconChanged;
            }
            mItemIcons.Clear();
        }

        void OnItemPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            // Re-point our icon subscription if the item swapped its Icon
            // reference (state advance), then redraw.
            if (sender is ITrackableItem item && mItemIcons.TryGetValue(item, out ImageReference prev))
            {
                ImageReference now = item.Icon;
                if (!ReferenceEquals(now, prev))
                {
                    if (prev != null) prev.PropertyChanged -= OnIconChanged;
                    if (now != null) now.PropertyChanged += OnIconChanged;
                    mItemIcons[item] = now;
                }
            }
            InvalidateVisual();
        }

        void OnIconChanged(object sender, PropertyChangedEventArgs e) => InvalidateVisual();

        static Thickness ParseThickness(string s, Thickness fallback)
        {
            if (string.IsNullOrWhiteSpace(s)) return fallback;
            try { return Thickness.Parse(s); } catch { return fallback; }
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            mRows.Clear();
            mContentWidth = 0;
            if (mGrid == null) return default;

            Thickness cell = ParseThickness(mGrid.ItemMargin, new Thickness(5));
            mOuter = ParseThickness(mGrid.LegacyMargin, default);

            double iconW = mGrid.ItemWidth, iconH = mGrid.ItemHeight;
            double cellW = iconW + cell.Left + cell.Right;
            double cellH = Math.Max(iconH + cell.Top + cell.Bottom, 10);

            double y = mOuter.Top;
            foreach (ItemList row in mGrid.Rows)
            {
                var r = new Row { Top = y, Width = row.Count * cellW };
                double relX = 0;
                foreach (ITrackableItem item in row)
                {
                    if (item != null)
                        r.Cells.Add(new Cell
                        {
                            Item = item,
                            RelX = relX + cell.Left,
                            Top = y + cell.Top,
                            W = iconW,
                            H = iconH
                        });
                    relX += cellW;
                }
                mRows.Add(r);
                mContentWidth = Math.Max(mContentWidth, r.Width);
                y += cellH;
            }

            return new Size(mOuter.Left + mContentWidth + mOuter.Right, y + mOuter.Bottom);
        }

        // Per-row left offset: centre the row within the content band of the
        // arranged width (matching the old centred ItemsControl). Falls back to
        // content width before the first arrange.
        double RowOffset(Row r)
        {
            double avail = Bounds.Width > 0 ? Bounds.Width : (mOuter.Left + mContentWidth + mOuter.Right);
            double band = avail - mOuter.Left - mOuter.Right;
            return mOuter.Left + Math.Max(0, (band - r.Width) / 2.0);
        }

        public override void Render(DrawingContext context)
        {
            base.Render(context);
            if (mRows.Count == 0) return;

            // Default interpolation (matching the old Image-based control, which
            // did not set BitmapInterpolationMode). A first cut forced
            // NearestNeighbour off a stale WPF comment, which made icons look
            // pixelated vs. the interpolated original.
            double badgeFont = mGrid?.BadgeFontSize ?? 12;
            foreach (Row r in mRows)
            {
                double off = RowOffset(r);
                foreach (Cell c in r.Cells)
                {
                    var rect = new Rect(off + c.RelX, c.Top, c.W, c.H);
                    if (c.Item.Icon?.ResolvedImage is IImage img)
                        context.DrawImage(img, rect);
                    string badge = c.Item.BadgeText;
                    if (!string.IsNullOrEmpty(badge))
                        DrawBadge(context, rect, badge, badgeFont);
                }
            }
        }

        // Render runs on every frame, so nothing here may allocate per cell.
        // FormattedText in particular shapes the text on construction, which is
        // far too expensive to redo for a badge whose value has not changed.
        static readonly Typeface sBadgeTypeface =
            new Typeface("Arial", FontStyle.Normal, FontWeight.Bold);
        static readonly IBrush sBadgeBackground =
            new ImmutableSolidColorBrush(Color.FromArgb(200, 0, 0, 0));
        static readonly Dictionary<(string, double), FormattedText> sBadgeTextCache =
            new Dictionary<(string, double), FormattedText>();

        static FormattedText BadgeText(string text, double fontSize)
        {
            var key = (text, fontSize);
            if (sBadgeTextCache.TryGetValue(key, out FormattedText cached))
                return cached;
            var ft = new FormattedText(
                text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                sBadgeTypeface, fontSize, Brushes.White);
            // Badge values are a small set (counts, short labels). The cap only
            // guards against a pack generating unbounded distinct strings.
            if (sBadgeTextCache.Count < 512)
                sBadgeTextCache[key] = ft;
            return ft;
        }

        static void DrawBadge(DrawingContext context, Rect iconRect, string text, double fontSize)
        {
            FormattedText ft = BadgeText(text, fontSize);
            double pad = 2, w = ft.Width + pad * 2, h = ft.Height + pad;
            var origin = new Point(iconRect.Right - w, iconRect.Bottom - h);
            context.FillRectangle(sBadgeBackground, new Rect(origin, new Size(w, h)));
            context.DrawText(ft, new Point(origin.X + pad, origin.Y + pad / 2));
        }

        ITrackableItem HitItem(Point p)
        {
            foreach (Row r in mRows)
            {
                double off = RowOffset(r);
                foreach (Cell c in r.Cells)
                {
                    if (new Rect(off + c.RelX, c.Top, c.W, c.H).Contains(p))
                        return c.Item;
                }
            }
            return null;
        }

        // ICustomHitTest: ensures the control receives pointer input over its
        // cells in every visual-tree context (including Popup overlay roots),
        // which a bare Control without a Background otherwise may not.
        public bool HitTest(Point point) => HitItem(point) != null;

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            if (mGrid == null) return;
            ITrackableItem hit = HitItem(e.GetPosition(this));
            if (hit == null) return;

            if (e.InitialPressMouseButton == MouseButton.Left) { Invoke(hit, left: true); e.Handled = true; }
            else if (e.InitialPressMouseButton == MouseButton.Right) { Invoke(hit, left: false); e.Handled = true; }
        }

        // Mirrors TrackableItemControl's Left/RightClickCommand.Execute so the
        // custom-drawn grid keeps the behaviour the old per-cell control gave for
        // free: capture-grid IClickHandler interception (checked BEFORE the
        // IgnoreUserInput guard, so capture mode can intercept read-only items),
        // an undo transaction around the state change, and location-refresh
        // batching. Calling item.OnLeftClick() raw (as a first cut did) silently
        // dropped undo support and capture interception.
        void Invoke(ITrackableItem item, bool left)
        {
            var ownerState = (item as EmoTracker.Core.DataModel.ModelTypeBase)?.OwnerState
                             as EmoTracker.Data.Sessions.TrackerState;
            using (new LocationDatabase.SuspendRefreshScope(ownerState?.Locations))
            {
                var handler = TrackableItemControl.GetClickHandler(this);
                if (handler != null && (left ? handler.OnLeftClick(item) : handler.OnRightClick(item)))
                    return;

                if (item.IgnoreUserInput) return;

                if (left) item.OnLeftClick(); else item.OnRightClick();
            }
        }
    }
}
