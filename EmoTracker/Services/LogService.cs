using EmoTracker.Core.Services.Backends;
using EmoTracker.Data;
using Serilog;
using Serilog.Configuration;
using Serilog.Core;
using Serilog.Events;
using System;

#pragma warning disable CS0618

namespace EmoTracker.Services
{
    class DeveloperTerminalSink : ILogEventSink
    {
        private readonly IFormatProvider mFormatProvider;

        private static readonly string[] sExcludedPrefixes = { "[Voice]", "[NDI]", "[MCP]", "[SNI]", "[NWA]" };

        public DeveloperTerminalSink(IFormatProvider formatProvider)
        {
            mFormatProvider = formatProvider;
        }

        public void Emit(LogEvent logEvent)
        {
            var message = logEvent.RenderMessage(mFormatProvider);

            foreach (var prefix in sExcludedPrefixes)
            {
                if (message.StartsWith(prefix, StringComparison.Ordinal))
                    return;
            }

            switch (logEvent.Level)
            {
                case LogEventLevel.Information:
                    Core.Services.Dispatch.BeginInvoke(() =>
                    {
                        ApplicationModel.Instance?.PrimaryState?.Scripts.Output(message);
                    });
                    break;

                case LogEventLevel.Warning:
                    Core.Services.Dispatch.BeginInvoke(() =>
                    {
                        ApplicationModel.Instance?.PrimaryState?.Scripts.OutputWarning(message);
                    });
                    break;

                case LogEventLevel.Error:
                case LogEventLevel.Fatal:
                    Core.Services.Dispatch.BeginInvoke(() =>
                    {
                        ApplicationModel.Instance?.PrimaryState?.Scripts.OutputError(message);
                    });
                    break;
            }

            if (logEvent.Exception != null)
            {
                Core.Services.Dispatch.BeginInvoke(() =>
                {
                    ApplicationModel.Instance?.PrimaryState?.Scripts.OutputException(logEvent.Exception);
                });
            }
        }
    }
    public static class DeveloperTerminalSinkExtensions
    {
        public static LoggerConfiguration DeveloperTerminal(this LoggerSinkConfiguration loggerConfiguration, IFormatProvider formatProvider = null)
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
}
