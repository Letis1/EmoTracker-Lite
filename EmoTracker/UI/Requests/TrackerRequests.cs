#nullable enable
using EmoTracker.Core.Services;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Avalonia.Threading;

namespace EmoTracker.UI.Requests;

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
    static readonly List<TrackerRequest> PendingRequests = [];

    public static event Action? Changed;

    public static IReadOnlyList<TrackerRequest> Pending => PendingRequests;

    public static void Submit(string description, object? target, Action work)
    {
        Dispatcher.UIThread.VerifyAccess();

        var request = new TrackerRequest(description, target);
        PendingRequests.Add(request);
        Changed?.Invoke();
        TrackerDispatch.Post(() =>
        {
            try
            {
                work();
            }
            finally
            {
                // Queued behind the change batch the work recorded,
                // so the UI has the new values before the request ends.
                TrackerDispatch.Post(() => Dispatcher.UIThread.Post(() => Complete(request)));
            }
        });
    }

    public static bool IsPending(object target)
    {
        foreach (var request in PendingRequests)
        {
            if (ReferenceEquals(request.Target, target)) { return true; }
        }

        return false;
    }

    public static int PendingCount(object target, out TimeSpan oldestAge)
    {
        var count = 0;
        oldestAge = TimeSpan.Zero;
        foreach (var request in PendingRequests)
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
        PendingRequests.Remove(request);
        Changed?.Invoke();
    }
}
