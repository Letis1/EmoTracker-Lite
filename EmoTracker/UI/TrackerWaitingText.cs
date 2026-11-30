#nullable enable
using EmoTracker.UI.Requests;
using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace EmoTracker.UI;

// Says what the UI is waiting for once the oldest request has waited long enough to feel slow.
public sealed class TrackerWaitingText : TextBlock
{
    static readonly TimeSpan ShowAfter = TimeSpan.FromMilliseconds(500);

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

        var oldest = TrackerRequests.Pending[0];
        var age = oldest.Age;
        IsVisible = age >= ShowAfter;
        if (!IsVisible) { return; }

        var state = ApplicationModel.Instance.PrimaryState;
        var activity = state?.Activity.Current;
        var waitingFor = activity == null ? oldest.Description : $"{oldest.Description}: {activity}";
        var queued = TrackerRequests.Pending.Count - 1;
        var more = queued > 0 ? $" (+{queued} queued)" : "";
        Text = $"{waitingFor}{more}, {age.TotalSeconds:0.0}s";
    }
}
