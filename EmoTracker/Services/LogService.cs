using EmoTracker.Core.Services;
using EmoTracker.Core.Services.Backends;
using System;
using Serilog;
using Serilog.Configuration;
using Serilog.Core;
using Serilog.Events;
using Log = Serilog.Log;

#pragma warning disable CS0618

namespace EmoTracker.Services;

class DeveloperTerminalSink(IFormatProvider formatProvider) : ILogEventSink
{
    readonly IFormatProvider _formatProvider = formatProvider;

    static readonly string[] ExcludedPrefixes = ["[NDI]", "[MCP]", "[SNI]", "[NWA]"];

    public void Emit(LogEvent logEvent)
    {
        var message = logEvent.RenderMessage(_formatProvider);

        foreach (var prefix in ExcludedPrefixes)
        {
            if (message.StartsWith(prefix, StringComparison.Ordinal)) { return; }
        }

        switch (logEvent.Level)
        {
            case LogEventLevel.Information:
                TrackerDispatch.Post(() =>
                {
                    ApplicationModel.Instance?.PrimaryState?.Scripts.Output(message);
                });
                break;

            case LogEventLevel.Warning:
                TrackerDispatch.Post(() =>
                {
                    ApplicationModel.Instance?.PrimaryState?.Scripts.OutputWarning(message);
                });
                break;

            case LogEventLevel.Error:
            case LogEventLevel.Fatal:
                TrackerDispatch.Post(() =>
                {
                    ApplicationModel.Instance?.PrimaryState?.Scripts.OutputError(message);
                });
                break;
        }

        if (logEvent.Exception != null)
        {
            TrackerDispatch.Post(() =>
            {
                ApplicationModel.Instance?.PrimaryState?.Scripts.OutputException(logEvent.Exception);
            });
        }
    }
}

public static class DeveloperTerminalSinkExtensions
{
    public static LoggerConfiguration DeveloperTerminal(this LoggerSinkConfiguration loggerConfiguration,
        IFormatProvider formatProvider = null)
    {
        return loggerConfiguration.Sink(new DeveloperTerminalSink(formatProvider));
    }
}

public class LogService : ILogServiceBackend
{
    public void Debug(string format, params object[] tokens)
    {
        Log.Debug(format, tokens);
    }

    public void Info(string format, params object[] tokens)
    {
        Log.Information(format, tokens);
    }

    public void Warn(string format, params object[] tokens)
    {
        Log.Warning(format, tokens);
    }

    public void Error(string format, params object[] tokens)
    {
        Log.Error(format, tokens);
    }

    public void Debug(Exception ex, string format, params object[] tokens)
    {
        Log.Debug(ex, format, tokens);
    }

    public void Info(Exception ex, string format, params object[] tokens)
    {
        Log.Information(ex, format, tokens);
    }

    public void Warn(Exception ex, string format, params object[] tokens)
    {
        Log.Warning(ex, format, tokens);
    }

    public void Error(Exception ex, string format, params object[] tokens)
    {
        Log.Error(ex, format, tokens);
    }
}
