#nullable enable
using EmoTracker.Core.Services.Backends;
using System;

namespace EmoTracker.Core.Services;

// Runs work on the thread that owns Lua and the tracker model.
public static class TrackerDispatch
{
    // Without a backend, as in tests, every thread counts as the tracker thread.
    public static bool CheckAccess()
    {
        ITrackerDispatchBackend? backend = TrackerDispatchService.Backend;
        return backend == null || backend.CheckAccess();
    }

    public static void Post(Action action)
    {
        ITrackerDispatchBackend? backend = TrackerDispatchService.Backend;
        if (backend == null)
        {
            action();
        }
        else
        {
            backend.Post(action);
        }
    }
}
