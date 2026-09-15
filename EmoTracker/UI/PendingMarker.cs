#nullable enable
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using System;
using System.Globalization;

namespace EmoTracker.UI;

// Marks a control whose requests are still waiting on the tracker, with how many are queued.
public sealed class PendingMarker : Control
{
    public static readonly StyledProperty<object?> TargetProperty =
        AvaloniaProperty.Register<PendingMarker, object?>(nameof(Target));

    static readonly IBrush _fill = new ImmutableSolidColorBrush(Color.FromRgb(r: 0xF0, g: 0xB0, b: 0x30));
    static readonly TimeSpan _showAfter = TimeSpan.FromMilliseconds(150);
    static readonly IBrush _textBrush = new ImmutableSolidColorBrush(Colors.Black);
    static readonly DispatcherTimer _ticker = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
    static readonly Typeface _typeface = new Typeface("Arial", FontStyle.Normal, FontWeight.Bold);

    int _count;

    static PendingMarker()
    {
        IsHitTestVisibleProperty.OverrideDefaultValue<PendingMarker>(false);
        _ticker.Tick += (_, _) => Refresh?.Invoke();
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

        int count = TrackerRequests.PendingCount(target, out TimeSpan oldestAge);
        return oldestAge >= _showAfter ? count : 0;
    }

    internal static void Draw(DrawingContext context, Rect bounds, int count)
    {
        const double SIZE = 10;

        if (count <= 0) { return; }

        FormattedText? text = count > 1 ? CountText(count) : null;
        double width = Math.Max(SIZE, (text?.Width ?? 0) + 4);
        var badge = new Rect(bounds.Left + 1, bounds.Top + 1, width, SIZE);
        context.DrawRectangle(_fill, pen: null, new RoundedRect(badge, SIZE / 2));
        if (text == null) { return; }

        var origin = new Point(badge.Center.X - text.Width / 2, badge.Center.Y - text.Height / 2);
        context.DrawText(text, origin);
    }

    public override void Render(DrawingContext context) => Draw(context, new Rect(Bounds.Size), _count);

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
            _typeface,
            emSize: 9,
            _textBrush
        );
    }

    static void OnRequestsChanged()
    {
        if (TrackerRequests.Pending.Count == 0)
        {
            _ticker.Stop();
        }
        else if (!_ticker.IsEnabled)
        {
            _ticker.Start();
        }
        Refresh?.Invoke();
    }

    void Update()
    {
        int count = CountFor(Target);
        if (count == _count) { return; }

        _count = count;
        InvalidateVisual();
    }
}
