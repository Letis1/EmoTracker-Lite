using System;
using System.Threading;
using System.Threading.Tasks;

namespace EmoTracker.Core.Services.Backends;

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
    static IDispatchServiceBackend _activeBackend;

    public static void SetServiceBackend(IDispatchServiceBackend backend)
    {
        var existing = Interlocked.Exchange(ref _activeBackend, backend);
        if (existing != backend && existing is IDisposable disposable)
        {
            disposable.Dispose();
        }
    }

    public static IDispatchServiceBackend Backend => _activeBackend;
}
