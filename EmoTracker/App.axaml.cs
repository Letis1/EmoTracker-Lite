using EmoTracker.Core;
using EmoTracker.Data;
using EmoTracker.Services;
using EmoTracker.UI.Media;
using System;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Serilog;
using Serilog.Events;
using DispatchService = EmoTracker.Core.Services.Backends.DispatchService;
using LogService = EmoTracker.Core.Services.Backends.LogService;
using TrackerDispatchService = EmoTracker.Core.Services.Backends.TrackerDispatchService;

namespace EmoTracker;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        LogService.SetServiceBackend(new Services.LogService());
        DispatchService.SetServiceBackend(new Services.DispatchService());
        TrackerDispatchService.SetServiceBackend(new Services.TrackerDispatchService());

        try
        {
            var logDirectory = UserDirectory.LogPath;
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Verbose()
                .Enrich.FromLogContext()
                .WriteTo.File(Path.Combine(logDirectory, "emotracker_log.txt"),
                    rollingInterval: RollingInterval.Day,
                    buffered: true,
                    flushToDiskInterval: TimeSpan.FromSeconds(5), restrictedToMinimumLevel: LogEventLevel.Information)
                .WriteTo.Console(restrictedToMinimumLevel: LogEventLevel.Information)
                .WriteTo.DeveloperTerminal()
                .CreateLogger();
        }
        catch (Exception)
        {
        }

        ApplicationSettings.CreateInstance();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;
            desktop.MainWindow = new MainWindow();

            desktop.Exit += (s, e) =>
            {
                try
                {
                    ImageReferenceService.Instance.Stop();

                    if (e.ApplicationExitCode == 0)
                    {
                        ApplicationModel.Instance.StopApplicationServices();
                    }
                }
                catch { }
                finally
                {
                    Log.CloseAndFlush();
                }
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
