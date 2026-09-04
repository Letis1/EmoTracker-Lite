using EmoTracker.Data;
using NetSparkleUpdater;
using NetSparkleUpdater.Enums;
using NetSparkleUpdater.SignatureVerifiers;
using Serilog;
using System;
using System.Threading.Tasks;

namespace EmoTracker.Services.Updates
{
    internal class EmoTrackerSparkleUpdater : SparkleUpdater
    {
        public EmoTrackerSparkleUpdater(string appcastUrl, Ed25519Checker signatureVerifier)
            : base(appcastUrl, signatureVerifier)
        {
        }

        protected override async Task RunDownloadedInstaller(string downloadFilePath)
        {
            await ZipInstallAndRelaunch.RunDownloadedInstallerAsync(downloadFilePath);
        }
    }

    public class UpdateService : IDisposable
    {
        private const string RepoOwner  = "EmoTracker-Community";
        private const string RepoName   = "EmoTracker";
        private const string AppCastUrl = $"https://github.com/{RepoOwner}/{RepoName}";

        private readonly EmoTrackerSparkleUpdater _sparkle;
        private bool _disposed;

        public static UpdateService Instance { get; } = new();

        private UpdateService()
        {
            var signatureVerifier = new Ed25519Checker(SecurityMode.Unsafe, null);

            var uiFactory = new UpdateUIFactory();

            _sparkle = new EmoTrackerSparkleUpdater(AppCastUrl, signatureVerifier)
            {
                UIFactory             = uiFactory,
                AppCastDataDownloader = new GitHubAppCastDataDownloader(RepoOwner, RepoName),
                RelaunchAfterUpdate   = true,
            };

            Log.Debug("[Update] AppCastUrl: {Url}", _sparkle.AppCastUrl);

            _sparkle.UpdateDetected      += (_, info) =>
                Log.Information("[Update] Update available: {Version}", info.LatestVersion);
            _sparkle.UpdateCheckFinished += (_, status) =>
                Log.Debug("[Update] Update check finished. Status: {Status}", status);
            _sparkle.DownloadStarted     += (_, _) =>
                Log.Information("[Update] Download started.");
            _sparkle.DownloadFinished    += (_, _) =>
                Log.Information("[Update] Download finished.");
            _sparkle.DownloadHadError    += (item, path, ex) =>
                Log.Warning("[Update] Download error for {Item}: {Err}", item?.DownloadLink, ex?.Message);
        }

        public void StartBackgroundCheck()
        {
            if (!ApplicationSettings.Instance.EnableAutoUpdateCheck)
            {
                Log.Debug("[Update] Auto update check disabled by user setting.");
                return;
            }

            Log.Debug("[Update] Starting background update check.");
            _sparkle.StartLoop(doInitialCheck: true, forceInitialCheck: false,
                checkFrequency: TimeSpan.FromHours(24));
        }

        public async Task CheckAndShowUpdateWindowAsync()
        {
            Log.Information("[Update] Manual update check triggered.");
            await _sparkle.CheckForUpdatesAtUserRequest();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _sparkle.Dispose();
        }
    }
}
