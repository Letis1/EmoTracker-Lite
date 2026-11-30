using EmoTracker.Data.Abstracts;
using EmoTracker.Data.Media;
using EmoTracker.UI.Copies;
using EmoTracker.UI.Media;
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
using Thickness = Avalonia.Thickness;

namespace EmoTracker.UI;

public class ItemGridView : Control, ICustomHitTest
{
    ItemGridCopy _grid;

    readonly Dictionary<ItemCopy, ImageReference> _itemIcons =
        [];

    readonly Dictionary<ItemCopy, IImage> _lastDecodedIcons = [];
    readonly Dictionary<ITrackableItem, int> _pendingCounts = [];
    ITrackableItem _pressedItem;
    readonly List<Row> _rows = [];
    double _contentWidth;
    Thickness _outer;

    sealed class Row
    {
        public double Top;
        public double Width;
        public readonly List<Cell> Cells = [];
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
        if (ReferenceEquals(grid, _grid)) { return; }

        _grid?.PropertyChanged -= OnGridChanged;

        UnhookItems();
        _grid = grid;
        _grid?.PropertyChanged += OnGridChanged;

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
        if (_grid == null) { return; }

        foreach (var row in _grid.Rows)
        {
            foreach (var item in row)
            {
                var view = TrackerCopies.ItemFor(item);
                if (view == null || _itemIcons.ContainsKey(view)) { continue; }

                view.PropertyChanged += OnItemPropertyChanged;
                var icon = view.Icon;
                _itemIcons[view] = icon;
                icon?.PropertyChanged += OnIconChanged;
            }
        }

        LayoutRebuildDiagnostics.NoteHookPass(_itemIcons.Count);
    }

    void UnhookItems()
    {
        foreach (var kv in _itemIcons)
        {
            kv.Key.PropertyChanged -= OnItemPropertyChanged;
            kv.Value?.PropertyChanged -= OnIconChanged;
        }

        _itemIcons.Clear();
        _lastDecodedIcons.Clear();
    }

    void OnItemPropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (sender is ItemCopy view && _itemIcons.TryGetValue(view, out var prev))
        {
            var now = view.Icon;
            if (!ReferenceEquals(now, prev))
            {
                prev?.PropertyChanged -= OnIconChanged;

                now?.PropertyChanged += OnIconChanged;

                _itemIcons[view] = now;
            }
        }

        InvalidateVisual();
    }

    void OnIconChanged(object sender, PropertyChangedEventArgs e)
    {
        InvalidateVisual();
    }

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
        var changed = false;
        foreach (var row in _rows)
        {
            foreach (var cell in row.Cells)
            {
                if (cell.Item == null) { continue; }

                var count = PendingMarker.CountFor(cell.Item);
                _pendingCounts.TryGetValue(cell.Item, out var drawn);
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
        if (string.IsNullOrWhiteSpace(s)) { return fallback; }

        try { return Thickness.Parse(s); }
        catch { return fallback; }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        _rows.Clear();
        _contentWidth = 0;
        if (_grid == null) { return default; }

        var cell = ParseThickness(_grid.ItemMargin, new Thickness(5));
        _outer = ParseThickness(_grid.LegacyMargin, default);

        double iconW = _grid.ItemWidth, iconH = _grid.ItemHeight;
        var cellW = iconW + cell.Left + cell.Right;
        var cellH = Math.Max(iconH + cell.Top + cell.Bottom, 10);

        var y = _outer.Top;
        foreach (var row in _grid.Rows)
        {
            var r = new Row { Top = y, Width = row.Count * cellW };
            double relX = 0;
            foreach (var item in row)
            {
                if (item != null)
                {
                    r.Cells.Add(new Cell
                    {
                        Item = item,
                        View = TrackerCopies.ItemFor(item),
                        RelX = relX + cell.Left,
                        Top = y + cell.Top,
                        W = iconW,
                        H = iconH,
                    });
                }

                relX += cellW;
            }

            _rows.Add(r);
            _contentWidth = Math.Max(_contentWidth, r.Width);
            y += cellH;
        }

        return new Size(_outer.Left + _contentWidth + _outer.Right, y + _outer.Bottom);
    }

    double RowOffset(Row r)
    {
        var avail = Bounds.Width > 0 ? Bounds.Width : (_outer.Left + _contentWidth + _outer.Right);
        var band = avail - _outer.Left - _outer.Right;
        return _outer.Left + Math.Max(0, (band - r.Width) / 2.0);
    }

    IImage DisplayIcon(ItemCopy item)
    {
        _lastDecodedIcons.TryGetValue(item, out var lastDecoded);
        var image = ImageReferenceService.Instance.ImageForDisplay(item.Icon, ref lastDecoded, prioritize: true);
        if (lastDecoded == null)
        {
            _lastDecodedIcons.Remove(item);
        }
        else
        {
            _lastDecodedIcons[item] = lastDecoded;
        }

        return image;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (_rows.Count == 0) { return; }

        var badgeFont = _grid?.BadgeFontSize ?? 12;
        _renderedScale = PixelArt.DeviceScale(this);

        // Cells abut. An antialiased shared edge blends each side with the background
        // instead of with its neighbour, which shows up as a seam along every cell.
        using (context.PushRenderOptions(new RenderOptions { EdgeMode = EdgeMode.Aliased }))
        {
            foreach (var r in _rows)
            {
                var off = RowOffset(r);
                foreach (var c in r.Cells)
                {
                    if (c.View != null && DisplayIcon(c.View) is { } img)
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

        foreach (var r in _rows)
        {
            var off = RowOffset(r);
            foreach (var c in r.Cells)
            {
                var badge = c.View?.BadgeText;
                if (!string.IsNullOrEmpty(badge))
                {
                    DrawBadge(context, new Rect(off + c.RelX, c.Top, c.W, c.H), badge, badgeFont,
                        c.View.BadgeTextColor);
                }
            }
        }

        foreach (var row in _rows)
        {
            var offset = RowOffset(row);
            foreach (var cell in row.Cells)
            {
                if (cell.Item == null || !_pendingCounts.TryGetValue(cell.Item, out var count)) { continue; }

                PendingMarker.Draw(context, new Rect(offset + cell.RelX, cell.Top, cell.W, cell.H), count);
            }
        }
    }

    static readonly Typeface BadgeTypeface =
        new Typeface("Arial", FontStyle.Normal, FontWeight.Bold);

    static readonly IBrush BadgeBackground =
        new ImmutableSolidColorBrush(Colors.Black);

    static readonly Dictionary<(string, double, string), FormattedText> BadgeTextCache =
        [];

    static readonly Dictionary<string, IBrush> BadgeBrushCache =
        [];

    static IBrush BadgeBrush(string color)
    {
        if (string.IsNullOrWhiteSpace(color)) { return Brushes.White; }

        if (BadgeBrushCache.TryGetValue(color, out var cached)) { return cached; }

        IBrush brush;
        try { brush = new ImmutableSolidColorBrush(Color.Parse(color)); }
        catch { brush = Brushes.White; }

        if (BadgeBrushCache.Count < 128)
        {
            BadgeBrushCache[color] = brush;
        }

        return brush;
    }

    static FormattedText BadgeText(string text, double fontSize, string color)
    {
        var key = (text, fontSize, color);
        if (BadgeTextCache.TryGetValue(key, out var cached)) { return cached; }

        var ft = new FormattedText(
            text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            BadgeTypeface, fontSize, BadgeBrush(color));
        if (BadgeTextCache.Count < 512)
        {
            BadgeTextCache[key] = ft;
        }

        return ft;
    }

    static Rect FitUniform(IImage image, Rect box)
    {
        var src = image.Size;
        if (src.Width <= 0 || src.Height <= 0) { return box; }

        var scale = Math.Min(box.Width / src.Width, box.Height / src.Height);
        return new Rect(box.X, box.Y, src.Width * scale, src.Height * scale);
    }

    static void DrawBadge(DrawingContext context, Rect iconRect, string text, double fontSize, string color)
    {
        var ft = BadgeText(text, fontSize, color);
        double pad = 2, w = ft.Width + pad * 2, h = ft.Height + pad;
        var origin = new Point(iconRect.Right - w, iconRect.Bottom - h);
        context.FillRectangle(BadgeBackground, new Rect(origin, new Size(w, h)));
        context.DrawText(ft, new Point(origin.X + pad, origin.Y + pad / 2));
    }

    ITrackableItem HitItem(Point p)
    {
        foreach (var r in _rows)
        {
            var off = RowOffset(r);
            foreach (var c in r.Cells)
            {
                if (new Rect(off + c.RelX, c.Top, c.W, c.H).Contains(p)) { return c.Item; }
            }
        }

        return null;
    }

    public bool HitTest(Point point)
    {
        return HitItem(point) != null;
    }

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
        if (_grid == null) { return; }

        var hit = HitItem(e.GetPosition(this));
        if (hit == null) { return; }

        if (e.InitialPressMouseButton == MouseButton.Left)
        {
            Invoke(hit, left: true);
            e.Handled = true;
        }
        else if (e.InitialPressMouseButton == MouseButton.Right)
        {
            Invoke(hit, left: false);
            e.Handled = true;
        }
    }

    void Invoke(ITrackableItem item, bool left)
    {
        var handler = TrackableItemControl.GetClickHandler(this);
        if (handler != null && (left ? handler.OnLeftClick(item) : handler.OnRightClick(item))) { return; }

        TrackableItemControl.SubmitClick(item, left);
    }
}
