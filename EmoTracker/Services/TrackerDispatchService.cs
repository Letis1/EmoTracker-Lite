using EmoTracker.Core.Services.Backends;
using System;
using Avalonia.Threading;

namespace EmoTracker.Services
{
    // The tracker thread is still the UI thread.
    public class TrackerDispatchService : ITrackerDispatchBackend
    {
        public bool CheckAccess()
        {
            return Dispatcher.UIThread.CheckAccess();
        }

        public void Post(Action action)
        {
            Dispatcher.UIThread.Post(action);
        }
    }
}
