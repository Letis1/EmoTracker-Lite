#nullable enable
using Avalonia.Threading;
using EmoTracker.Core.Services;
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace EmoTracker.UI;

public sealed class TrackerRequest(string description, object? target)
{
    public string Description { get; } = description;

    public object? Target { get; } = target;

    public long SubmittedTimestamp { get; } = Stopwatch.GetTimestamp();

    public TimeSpan Age => Stopwatch.GetElapsedTime(SubmittedTimestamp);
}

// User input reaches the tracker through requests, so the UI always knows what it is still waiting for.
public static class TrackerRequests
{
    static readonly List<TrackerRequest> _pending = [];

    public static event Action? Changed;

    public static IReadOnlyList<TrackerRequest> Pending => _pending;

    public static void Submit(string description, object? target, Action work)
    {
        Dispatcher.UIThread.VerifyAccess();

        var request = new TrackerRequest(description, target);
        _pending.Add(request);
        Changed?.Invoke();
        TrackerDispatch.Post(() =>
        {
            try
            {
                work();
            }
            finally
            {
                // Queued behind the change batch the work recorded, so the UI has the new values before the request ends.
                TrackerDispatch.Post(() => Dispatcher.UIThread.Post(() => Complete(request)));
            }
        });
    }

    public static bool IsPending(object target)
    {
        foreach (TrackerRequest request in _pending)
        {
            if (ReferenceEquals(request.Target, target)) { return true; }
        }
        return false;
    }

    public static int PendingCount(object target, out TimeSpan oldestAge)
    {
        int count = 0;
        oldestAge = TimeSpan.Zero;
        foreach (TrackerRequest request in _pending)
        {
            if (!ReferenceEquals(request.Target, target)) { continue; }

            if (count == 0)
            {
                oldestAge = request.Age;
            }
            count++;
        }
        return count;
    }

    static void Complete(TrackerRequest request)
    {
        _pending.Remove(request);
        Changed?.Invoke();
    }
}
