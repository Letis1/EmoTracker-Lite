using Avalonia.Controls;
using Avalonia.Threading;
using EmoTracker.UI;
using NetSparkleUpdater;
using NetSparkleUpdater.Interfaces;
using NetSparkleUpdater.UI.Avalonia;
using System.Collections.Generic;

namespace EmoTracker.Services.Updates
{
    public class UpdateUIFactory : UIFactory
    {
        public UpdateUIFactory() : base(null) { }

        public override ICheckingForUpdates ShowCheckingForUpdates()
        {
            return OnUIThread(() =>
            {
                var window = new EmoTracker.UI.CheckingForUpdatesWindow();
                window.Show(MainWindow);
                return window;
            });
        }

        public override void ShowVersionIsUpToDate()
        {
            Dispatcher.UIThread.Post(() => new ApplicationIsUpToDateWindow().Show(MainWindow));
        }

        public override IUpdateAvailable CreateUpdateAvailableWindow(
            List<AppCastItem> updates,
            ISignatureVerifier signatureVerifier,
            string currentVersion,
            string appName,
            bool isUpdateAlreadyDownloaded)
        {
            return OnUIThread(() => new EmoTracker.UI.UpdateAvailableWindow(updates, currentVersion, appName));
        }

        public override IDownloadProgress CreateProgressWindow(string downloadTitle, string actionButtonTitleAfterDownload)
        {
            return OnUIThread(() => new EmoTracker.UI.UpdateDownloadWindow(downloadTitle, actionButtonTitleAfterDownload));
        }

        internal static Window MainWindow =>
            (Avalonia.Application.Current?.ApplicationLifetime
                as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)
            ?.MainWindow;

        private static T OnUIThread<T>(System.Func<T> func)
        {
            if (Dispatcher.UIThread.CheckAccess())
                return func();
            return Dispatcher.UIThread.InvokeAsync(func).GetAwaiter().GetResult();
        }
    }
}
