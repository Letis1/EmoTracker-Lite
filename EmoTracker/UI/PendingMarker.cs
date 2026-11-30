#nullable enable
using EmoTracker.UI.Requests;
using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;

namespace EmoTracker.UI;

// Marks a control whose requests are still waiting on the tracker, with how many are queued.
public sealed class PendingMarker : Control
{
    public static readonly StyledProperty<object?> TargetProperty =
        AvaloniaProperty.Register<PendingMarker, object?>(nameof(Target));

    static readonly IBrush Fill = new ImmutableSolidColorBrush(Color.FromRgb(r: 0xF0, g: 0xB0, b: 0x30));
    static readonly TimeSpan ShowAfter = TimeSpan.FromMilliseconds(150);
    static readonly IBrush TextBrush = new ImmutableSolidColorBrush(Colors.Black);
    static readonly DispatcherTimer Ticker = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
    static readonly Typeface CountTypeface = new Typeface("Arial", FontStyle.Normal, FontWeight.Bold);

    int _count;

    static PendingMarker()
    {
        IsHitTestVisibleProperty.OverrideDefaultValue<PendingMarker>(false);
        Ticker.Tick += (_, _) => Refresh?.Invoke();
        TrackerRequests.Changed += OnRequestsChanged;
    }

    // Raised while requests are pending and when the pending list changes.
    internal static event Action? Refresh;

    public object? Target
    {
        get => GetValue(TargetProperty);
        set => SetValue(TargetProperty, value);
    }

    internal static int CountFor(object? target)
    {
        if (target == null) { return 0; }

        var count = TrackerRequests.PendingCount(target, out var oldestAge);
        return oldestAge >= ShowAfter ? count : 0;
    }

    internal static void Draw(DrawingContext context, Rect bounds, int count)
    {
        const double size = 10;

        if (count <= 0) { return; }

        var text = count > 1 ? CountText(count) : null;
        var width = Math.Max(size, (text?.Width ?? 0) + 4);
        var badge = new Rect(bounds.Left + 1, bounds.Top + 1, width, size);
        context.DrawRectangle(Fill, pen: null, new RoundedRect(badge, size / 2));
        if (text == null) { return; }

        var origin = new Point(badge.Center.X - text.Width / 2, badge.Center.Y - text.Height / 2);
        context.DrawText(text, origin);
    }

    public override void Render(DrawingContext context)
    {
        Draw(context, new Rect(Bounds.Size), _count);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Refresh += Update;
        Update();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Refresh -= Update;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TargetProperty) { Update(); }
    }

    static FormattedText CountText(int count)
    {
        return new FormattedText(
            count.ToString(CultureInfo.InvariantCulture),
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            CountTypeface,
            emSize: 9,
            TextBrush
        );
    }

    static void OnRequestsChanged()
    {
        if (TrackerRequests.Pending.Count == 0)
        {
            Ticker.Stop();
        }
        else if (!Ticker.IsEnabled)
        {
            Ticker.Start();
        }

        Refresh?.Invoke();
    }

    void Update()
    {
        var count = CountFor(Target);
        if (count == _count) { return; }

        _count = count;
        InvalidateVisual();
    }
}
