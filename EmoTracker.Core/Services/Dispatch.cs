using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace EmoTracker.Core.Services
{
    #region -- Backend --
    namespace Backends
    {
        public interface IDispatchServiceBackend
        {
            void Invoke(Action action);

            void BeginInvoke(Action action);

            T Invoke<T>(Func<T> func);

            Task Invoke(Func<Task> func);

            Task BeginInvoke(Func<Task> func);
        }

        public static class DispatchService
        {
            static IDispatchServiceBackend mActiveBackend;

            public static void SetServiceBackend(IDispatchServiceBackend backend)
            {
                var existing = Interlocked.Exchange(ref mActiveBackend, backend);
                if (existing != backend && existing is IDisposable disposable)
                    disposable.Dispose();
            }

            public static IDispatchServiceBackend Backend
            {
                get { return mActiveBackend; }
            }
        }
    }

    #endregion

    public static class Dispatch
    {
        public static void Invoke(Action action)
        {
            var backend = Backends.DispatchService.Backend;
            if (backend != null)
                backend.Invoke(action);
        }

        public static void BeginInvoke(Action action)
        {
            var backend = Backends.DispatchService.Backend;
            if (backend != null)
                backend.BeginInvoke(action);
        }

        public static T Invoke<T>(Func<T> func)
        {
            var backend = Backends.DispatchService.Backend;
            if (backend != null)
                return backend.Invoke(func);
            return func();
        }

        public static Task Invoke(Func<Task> func)
        {
            var backend = Backends.DispatchService.Backend;
            if (backend != null)
                return backend.Invoke(func);
            return func();
        }

        public static Task BeginInvoke(Func<Task> func)
        {
            var backend = Backends.DispatchService.Backend;
            if (backend != null)
                return backend.BeginInvoke(func);
            return func();
        }
    }
}
