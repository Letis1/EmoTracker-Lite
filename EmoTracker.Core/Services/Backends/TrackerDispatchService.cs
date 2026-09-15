#nullable enable
using System;
using System.Threading;

namespace EmoTracker.Core.Services.Backends;

public interface ITrackerDispatchBackend
{
    bool CheckAccess();

    void Post(Action action);
}

public static class TrackerDispatchService
{
    static ITrackerDispatchBackend? _backend;

    public static ITrackerDispatchBackend? Backend => _backend;

    public static void SetServiceBackend(ITrackerDispatchBackend backend)
    {
        Interlocked.Exchange(ref _backend, backend);
    }
}
