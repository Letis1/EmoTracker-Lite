using System;
using System.Threading;

namespace EmoTracker.Core.Services
{
    #region -- Backend --
    namespace Backends
    {
        public interface ITrackerDispatchBackend
        {
            bool CheckAccess();

            void Post(Action action);
        }

        public static class TrackerDispatchService
        {
            static ITrackerDispatchBackend mActiveBackend;

            public static void SetServiceBackend(ITrackerDispatchBackend backend)
            {
                Interlocked.Exchange(ref mActiveBackend, backend);
            }

            public static ITrackerDispatchBackend Backend
            {
                get { return mActiveBackend; }
            }
        }
    }

    #endregion

    // Runs work on the thread that owns Lua and the tracker model.
    public static class TrackerDispatch
    {
        // Without a backend, as in tests, every thread counts as the tracker thread.
        public static bool CheckAccess()
        {
            var backend = Backends.TrackerDispatchService.Backend;
            return backend == null || backend.CheckAccess();
        }

        public static void Post(Action action)
        {
            var backend = Backends.TrackerDispatchService.Backend;
            if (backend != null)
                backend.Post(action);
            else
                action();
        }
    }
}
