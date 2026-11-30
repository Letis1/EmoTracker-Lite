using EmoTracker.Core.Services.Backends;
using System;

namespace EmoTracker.Core.Services;

public static class Log
{
    public static void Debug(string format, params object[] tokens)
    {
        var backend = LogService.Backend;
        backend?.Debug(format, tokens);
    }

    public static void Info(string format, params object[] tokens)
    {
        var backend = LogService.Backend;
        backend?.Info(format, tokens);
    }

    public static void Warn(string format, params object[] tokens)
    {
        var backend = LogService.Backend;
        backend?.Warn(format, tokens);
    }

    public static void Error(string format, params object[] tokens)
    {
        var backend = LogService.Backend;
        backend?.Error(format, tokens);
    }

    public static void Debug(Exception ex, string format, params object[] tokens)
    {
        var backend = LogService.Backend;
        backend?.Debug(ex, format, tokens);
    }

    public static void Info(Exception ex, string format, params object[] tokens)
    {
        var backend = LogService.Backend;
        backend?.Info(ex, format, tokens);
    }

    public static void Warn(Exception ex, string format, params object[] tokens)
    {
        var backend = LogService.Backend;
        backend?.Warn(ex, format, tokens);
    }

    public static void Error(Exception ex, string format, params object[] tokens)
    {
        var backend = LogService.Backend;
        backend?.Error(ex, format, tokens);
    }
}
