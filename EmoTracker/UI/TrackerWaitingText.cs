#nullable enable
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using EmoTracker.Data.Sessions;
using System;

namespace EmoTracker.UI;

// Says what the UI is waiting for once the oldest request has waited long enough to feel slow.
public sealed class TrackerWaitingText : TextBlock
{
    static readonly TimeSpan _showAfter = TimeSpan.FromMilliseconds(500);

    readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };

    public TrackerWaitingText()
    {
        IsVisible = false;
        _timer.Tick += (_, _) => Update();
    }

    protected override Type StyleKeyOverride => typeof(TextBlock);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        TrackerRequests.Changed += Update;
        Update();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        TrackerRequests.Changed -= Update;
        _timer.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    void Update()
    {
        if (TrackerRequests.Pending.Count == 0)
        {
            _timer.Stop();
            IsVisible = false;
            return;
        }

        if (!_timer.IsEnabled) { _timer.Start(); }

        TrackerRequest oldest = TrackerRequests.Pending[0];
        TimeSpan age = oldest.Age;
        IsVisible = age >= _showAfter;
        if (!IsVisible) { return; }

        TrackerState? state = ApplicationModel.Instance.PrimaryState;
        string? activity = state?.Activity.Current;
        string waitingFor = activity == null ? oldest.Description : $"{oldest.Description}: {activity}";
        int queued = TrackerRequests.Pending.Count - 1;
        string more = queued > 0 ? $" (+{queued} queued)" : "";
        Text = $"{waitingFor}{more}, {age.TotalSeconds:0.0}s";
    }
}
