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
using EmoTracker.UI.Media;
using EmoTracker.Data.Items;
using EmoTracker.Data.Media;
using Thickness = Avalonia.Thickness;

namespace EmoTracker.UI
{
    public class ItemGridView : Control, ICustomHitTest
    {
        ItemGridCopy mGrid;

        readonly Dictionary<ItemCopy, ImageReference> mItemIcons =
            new Dictionary<ItemCopy, ImageReference>();

        readonly Dictionary<ITrackableItem, int> _pendingCounts = new Dictionary<ITrackableItem, int>();
        ITrackableItem _pressedItem;
        readonly List<Row> mRows = new List<Row>();
        double mContentWidth;
        Thickness mOuter;

        sealed class Row
        {
            public double Top;
            public double Width;
            public readonly List<Cell> Cells = new List<Cell>();
        }

        struct Cell
        {
            public ITrackableItem Item;
            public ItemCopy View;
            public double RelX;
            public double Top;
            public double W, H;
        }

        public ItemGridView()
        {
            ClipToBounds = false;
        }

        protected override void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);
            Attach(DataContext as ItemGridCopy);
        }

        void Attach(ItemGridCopy grid)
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
            foreach (IReadOnlyList<ITrackableItem> row in mGrid.Rows)
                foreach (ITrackableItem item in row)
                {
                    ItemCopy view = TrackerCopies.ItemFor(item);
                    if (view == null || mItemIcons.ContainsKey(view)) continue;
                    view.PropertyChanged += OnItemPropertyChanged;
                    ImageReference icon = view.Icon;
                    mItemIcons[view] = icon;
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
            if (sender is ItemCopy view && mItemIcons.TryGetValue(view, out ImageReference prev))
            {
                ImageReference now = view.Icon;
                if (!ReferenceEquals(now, prev))
                {
                    if (prev != null) prev.PropertyChanged -= OnIconChanged;
                    if (now != null) now.PropertyChanged += OnIconChanged;
                    mItemIcons[view] = now;
                }
            }
            InvalidateVisual();
        }

        void OnIconChanged(object sender, PropertyChangedEventArgs e) => InvalidateVisual();

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            PendingMarker.Refresh += UpdatePending;
            LayoutUpdated += OnLayoutUpdated;
            UpdatePending();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            PendingMarker.Refresh -= UpdatePending;
            LayoutUpdated -= OnLayoutUpdated;
            base.OnDetachedFromVisualTree(e);
        }

        double _renderedScale;

        // A zoom above the grid rescales its last drawing without asking it to draw again.
        void OnLayoutUpdated(object sender, EventArgs e)
        {
            if (Math.Abs(PixelArt.DeviceScale(this) - _renderedScale) < 0.000001) { return; }

            InvalidateVisual();
        }

        void UpdatePending()
        {
            bool changed = false;
            foreach (Row row in mRows)
            {
                foreach (Cell cell in row.Cells)
                {
                    if (cell.Item == null) { continue; }

                    int count = PendingMarker.CountFor(cell.Item);
                    _pendingCounts.TryGetValue(cell.Item, out int drawn);
                    if (count == drawn) { continue; }

                    changed = true;
                    if (count == 0)
                    {
                        _pendingCounts.Remove(cell.Item);
                    }
                    else
                    {
                        _pendingCounts[cell.Item] = count;
                    }
                }
            }

            if (changed) { InvalidateVisual(); }
        }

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
            foreach (IReadOnlyList<ITrackableItem> row in mGrid.Rows)
            {
                var r = new Row { Top = y, Width = row.Count * cellW };
                double relX = 0;
                foreach (ITrackableItem item in row)
                {
                    if (item != null)
                        r.Cells.Add(new Cell
                        {
                            Item = item,
                            View = TrackerCopies.ItemFor(item),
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

            double badgeFont = mGrid?.BadgeFontSize ?? 12;
            _renderedScale = PixelArt.DeviceScale(this);

            // Cells abut. An antialiased shared edge blends each side with the background
            // instead of with its neighbour, which shows up as a seam along every cell.
            using (context.PushRenderOptions(new RenderOptions { EdgeMode = EdgeMode.Aliased }))
            {
                foreach (Row r in mRows)
                {
                    double off = RowOffset(r);
                    foreach (Cell c in r.Cells)
                    {
                        if (c.View?.Icon?.ResolvedImage is IImage img)
                        {
                            var box = new Rect(off + c.RelX, c.Top, c.W, c.H);
                            if (c.Item != null && ReferenceEquals(c.Item, _pressedItem))
                            {
                                box = PressFeedback.Shrink(box);
                            }
                            PixelArt.Draw(context, img, new Rect(img.Size), FitUniform(img, box), _renderedScale);
                        }
                    }
                }
            }

            foreach (Row r in mRows)
            {
                double off = RowOffset(r);
                foreach (Cell c in r.Cells)
                {
                    string badge = c.View?.BadgeText;
                    if (!string.IsNullOrEmpty(badge))
                    {
                        DrawBadge(context, new Rect(off + c.RelX, c.Top, c.W, c.H), badge, badgeFont,
                            c.View.BadgeTextColor);
                    }
                }
            }

            foreach (Row row in mRows)
            {
                double offset = RowOffset(row);
                foreach (Cell cell in row.Cells)
                {
                    if (cell.Item == null || !_pendingCounts.TryGetValue(cell.Item, out int count)) { continue; }

                    PendingMarker.Draw(context, new Rect(offset + cell.RelX, cell.Top, cell.W, cell.H), count);
                }
            }
        }

        static readonly Typeface sBadgeTypeface =
            new Typeface("Arial", FontStyle.Normal, FontWeight.Bold);
        static readonly IBrush sBadgeBackground =
            new ImmutableSolidColorBrush(Colors.Black);
        static readonly Dictionary<(string, double, string), FormattedText> sBadgeTextCache =
            new Dictionary<(string, double, string), FormattedText>();
        static readonly Dictionary<string, IBrush> sBadgeBrushCache =
            new Dictionary<string, IBrush>();

        static IBrush BadgeBrush(string color)
        {
            if (string.IsNullOrWhiteSpace(color)) { return Brushes.White; }
            if (sBadgeBrushCache.TryGetValue(color, out IBrush cached)) { return cached; }
            IBrush brush;
            try { brush = new ImmutableSolidColorBrush(Color.Parse(color)); }
            catch { brush = Brushes.White; }
            if (sBadgeBrushCache.Count < 128)
            {
                sBadgeBrushCache[color] = brush;
            }
            return brush;
        }

        static FormattedText BadgeText(string text, double fontSize, string color)
        {
            var key = (text, fontSize, color);
            if (sBadgeTextCache.TryGetValue(key, out FormattedText cached))
                return cached;
            var ft = new FormattedText(
                text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                sBadgeTypeface, fontSize, BadgeBrush(color));
            if (sBadgeTextCache.Count < 512)
                sBadgeTextCache[key] = ft;
            return ft;
        }

        static Rect FitUniform(IImage image, Rect box)
        {
            Size src = image.Size;
            if (src.Width <= 0 || src.Height <= 0) return box;
            double scale = Math.Min(box.Width / src.Width, box.Height / src.Height);
            return new Rect(box.X, box.Y, src.Width * scale, src.Height * scale);
        }

        static void DrawBadge(DrawingContext context, Rect iconRect, string text, double fontSize, string color)
        {
            FormattedText ft = BadgeText(text, fontSize, color);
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

        public bool HitTest(Point point) => HitItem(point) != null;

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            SetPressed(HitItem(e.GetPosition(this)));
        }

        protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
        {
            base.OnPointerCaptureLost(e);
            SetPressed(null);
        }

        protected override void OnPointerExited(PointerEventArgs e)
        {
            base.OnPointerExited(e);
            SetPressed(null);
        }

        void SetPressed(ITrackableItem item)
        {
            if (ReferenceEquals(item, _pressedItem)) { return; }

            _pressedItem = item;
            InvalidateVisual();
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            SetPressed(null);
            if (mGrid == null) return;
            ITrackableItem hit = HitItem(e.GetPosition(this));
            if (hit == null) return;

            if (e.InitialPressMouseButton == MouseButton.Left) { Invoke(hit, left: true); e.Handled = true; }
            else if (e.InitialPressMouseButton == MouseButton.Right) { Invoke(hit, left: false); e.Handled = true; }
        }

        void Invoke(ITrackableItem item, bool left)
        {
            TrackableItemControl.IClickHandler handler = TrackableItemControl.GetClickHandler(this);
            if (handler != null && (left ? handler.OnLeftClick(item) : handler.OnRightClick(item))) { return; }

            TrackableItemControl.SubmitClick(item, left);
        }
    }
}
