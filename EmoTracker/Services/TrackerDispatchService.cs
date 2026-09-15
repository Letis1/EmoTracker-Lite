#nullable enable
using Avalonia.Threading;
using EmoTracker.Core.Services.Backends;
using System;

namespace EmoTracker.Services;

// The tracker thread is still the UI thread.
public sealed class TrackerDispatchService : ITrackerDispatchBackend
{
    public bool CheckAccess() => Dispatcher.UIThread.CheckAccess();

    public void Post(Action action) => Dispatcher.UIThread.Post(action);
}
