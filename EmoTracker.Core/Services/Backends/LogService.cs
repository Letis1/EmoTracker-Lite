using System;
using System.Threading;

namespace EmoTracker.Core.Services.Backends;

public interface ILogServiceBackend
{
    void Debug(string format, params object[] tokens);
    void Info(string format, params object[] tokens);
    void Warn(string format, params object[] tokens);
    void Error(string format, params object[] tokens);

    void Debug(Exception ex, string format, params object[] tokens);
    void Info(Exception ex, string format, params object[] tokens);
    void Warn(Exception ex, string format, params object[] tokens);
    void Error(Exception ex, string format, params object[] tokens);
}

public static class LogService
{
    static ILogServiceBackend _activeBackend;

    public static void SetServiceBackend(ILogServiceBackend backend)
    {
        var existing = Interlocked.Exchange(ref _activeBackend, backend);
        if (existing != backend && existing is IDisposable disposable)
        {
            disposable.Dispose();
        }
    }

    public static ILogServiceBackend Backend => _activeBackend;
}
