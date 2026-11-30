#nullable enable
using EmoTracker.Core.Services;
using EmoTracker.Core.Services.Backends;
using System;
using System.Collections.Concurrent;
using System.Threading;

namespace EmoTracker.Services;

// Lua and the tracker model run on this thread, so slow pack work never blocks the UI.
public sealed class TrackerDispatchService : ITrackerDispatchBackend
{
    readonly BlockingCollection<Action> _queue = [];
    readonly Thread _thread;

    public TrackerDispatchService()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "Tracker" };
        _thread.Start();
    }

    public bool CheckAccess()
    {
        return Thread.CurrentThread == _thread;
    }

    public void Post(Action action)
    {
        _queue.Add(action);
    }

    void Run()
    {
        SynchronizationContext.SetSynchronizationContext(new TrackerSynchronizationContext(this));
        foreach (var action in _queue.GetConsumingEnumerable())
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                // One failed request must not stop the thread every later request waits on.
                Log.Error(e, "[TrackerThread] Posted work failed");
            }
        }
    }

    // Awaits inside tracker work resume on the tracker thread.
    sealed class TrackerSynchronizationContext(TrackerDispatchService owner) : SynchronizationContext
    {
        public override SynchronizationContext CreateCopy()
        {
            return this;
        }

        public override void Post(SendOrPostCallback callback, object? state)
        {
            owner.Post(() => callback(state));
        }
    }
}
