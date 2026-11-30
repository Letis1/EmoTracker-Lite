using EmoTracker.Core.Services.Backends;
using System;
using System.Threading.Tasks;

namespace EmoTracker.Core.Services;

public static class Dispatch
{
    public static void Invoke(Action action)
    {
        var backend = DispatchService.Backend;
        backend?.Invoke(action);
    }

    public static void BeginInvoke(Action action)
    {
        var backend = DispatchService.Backend;
        backend?.BeginInvoke(action);
    }

    public static T Invoke<T>(Func<T> func)
    {
        var backend = DispatchService.Backend;
        return backend != null ? backend.Invoke(func) : func();
    }

    public static Task Invoke(Func<Task> func)
    {
        var backend = DispatchService.Backend;
        return backend != null ? backend.Invoke(func) : func();
    }

    public static Task BeginInvoke(Func<Task> func)
    {
        var backend = DispatchService.Backend;
        return backend != null ? backend.BeginInvoke(func) : func();
    }
}
