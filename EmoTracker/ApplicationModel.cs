#nullable enable annotations
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Threading;
using EmoTracker.Core;
using EmoTracker.Core.Services;
using EmoTracker.Data;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Layout;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Scripting;
using EmoTracker.Data.Sessions;
using EmoTracker.Notifications;
using EmoTracker.Services;
using EmoTracker.UI;
using EmoTracker.UI.Converters;
using EmoTracker.UI.Media;
using EmoTracker.UI.Media.Utility;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Timers;

namespace EmoTracker;

public class ApplicationModel : ObservableSingleton<ApplicationModel>, ICodeProvider, INotificationService
{
    public AsyncDelegateCommand RefreshCommand { get; private set; }
    public DelegateCommand ResetUserDataCommand { get; private set; }
    public DelegateCommand OpenPackOverrideFolderCommand { get; private set; }
    public AsyncDelegateCommand ActivatePackCommand { get; private set; }
    public DelegateCommand ShowPackageManagerCommand { get; private set; }
    public DelegateCommand ExportPackageOverrideCommand { get; private set; }
    public DelegateCommand ShowBroadcastViewCommand { get; private set; }
    public DelegateCommand ShowDeveloperTerminalCommand { get; private set; }

    public AsyncDelegateCommand SaveCommand { get; private set; }
    public AsyncDelegateCommand SaveAsCommand { get; private set; }
    public AsyncDelegateCommand OpenCommand { get; private set; }

    public DelegateCommand OpenPackageDocumentationCommand { get; private set; }

    public DelegateCommand ResetLayoutScaleCommand { get; private set; }

    public DelegateCommand InstallPackageCommand { get; private set; }

    public DelegateCommand UninstallPackageCommand { get; private set; }

    Layout mTrackerLayout;

    bool mIsPackageLoading;
    public bool IsPackageLoading
    {
        get => mIsPackageLoading;
        private set => SetProperty(ref mIsPackageLoading, value);
    }

    string mPackageLoadStatus;
    public string PackageLoadStatus
    {
        get => mPackageLoadStatus;
        private set => SetProperty(ref mPackageLoadStatus, value);
    }

    internal MainWindow MainWindow { get; set; }

    bool mIsSendingNdi;
    public bool IsSendingNdi
    {
        get => mIsSendingNdi;
        set => SetProperty(ref mIsSendingNdi, value);
    }

    void PersistLastActivePackage()
    {
        var pi = PrimaryState?.PackageInstance;
        var pkg = pi?.GamePackage;
        if (pkg == null) return;

        var settings = ApplicationSettings.Instance;
        settings.LastActivePackage = pkg.UniqueId;
        settings.LastActivePackageVariant = pi.ActiveVariant?.UniqueId;
    }

    private PackageInstance mActivePackageInstance;

    public PackageInstance ActivePackageInstance
    {
        get { return mActivePackageInstance; }
        private set
        {
            if (!SetProperty(ref mActivePackageInstance, value)) return;
            NotifyPropertyChanged(nameof(PrimaryState));
            NotifyPropertyChanged(nameof(PrimarySettings));
            NotifyPropertyChanged(nameof(PrimaryNoteTakingSite));
            NotifyPropertyChanged(nameof(PrimaryAutoTracker));
        }
    }

    TrackerState mPrimaryState;

    public TrackerState PrimaryState
    {
        get
        {
            // Falls back to the active package's first state during
            // initial pack-load, before a tab has been selected.
            if (mPrimaryState != null)
                return mPrimaryState;
            return mActivePackageInstance?.State;
        }
        internal set
        {
            if (!SetProperty(ref mPrimaryState, value)) return;

            NotifyPropertyChanged(nameof(PrimarySettings));
            NotifyPropertyChanged(nameof(PrimaryNoteTakingSite));
            NotifyPropertyChanged(nameof(PrimaryAutoTracker));
            NotifyPropertyChanged(nameof(MainWindowTitle));
            NotifyPropertyChanged(nameof(HasActiveState));
            NotifyPropertyChanged(nameof(BroadcastLayout));
            NotifyPropertyChanged(nameof(ActiveGamePackage));
            NotifyPropertyChanged(nameof(ActiveGamePackageVariant));
            PersistLastActivePackage();
        }
    }

    public bool HasActiveState => PrimaryState != null;

    public SettingsCopy PrimarySettings => TrackerCopies.SettingsFor(PrimaryState);

    public NoteTakingSiteCopy PrimaryNoteTakingSite => TrackerCopies.NoteSiteFor(PrimaryState);

    public AutoTrackerCopy PrimaryAutoTracker => TrackerCopies.AutoTrackerFor(PrimaryState);

    public string MainWindowTitle
    {
        get
        {
            if (ActiveGamePackage == null)
                return "EmoTracker Lite";

            if (ActiveGamePackageVariant == null)
                return $"EmoTracker Lite - {ActiveGamePackage.DisplayName}";

            return $"EmoTracker Lite - {ActiveGamePackage.DisplayName} ({ActiveGamePackageVariant.DisplayName})";
        }
    }

    Layout mLegacyBroadcastLayout;

    public Layout BroadcastLayout
        => PrimaryState?.Layouts?.FindLayout("tracker_broadcast") ?? mLegacyBroadcastLayout;

    public void RefreshBroadcastLayout() => NotifyPropertyChanged(nameof(BroadcastLayout));

    public Layout TrackerLayout
    {
        get { return mTrackerLayout; }
        protected set
        {
            SetProperty(ref mTrackerLayout, value);
            NotifyPropertyChanged("TrackerHorizontalLayout");
            NotifyPropertyChanged("TrackerVerticalLayout");
        }
    }

    public Layout TrackerHorizontalLayout
    {
        get
        {
            if (field != null)
                return field;

            return mTrackerLayout;
        }

        protected set { SetProperty(ref field, value); }
    }

    public Layout TrackerVerticalLayout
    {
        get
        {
            if (field != null)
                return field;

            return mTrackerLayout;
        }

        protected set { SetProperty(ref field, value); }
    }

    public Layout TrackerCaptureItemLayout
    {
        get { return field; }
        protected set { SetProperty(ref field, value); }
    }

    public ApplicationModel()
    {
        InitializeNotifications();

        PackageManager.CreateInstance();

        InitializePackageManagerViews();

        ActiveSession.PrimaryStateResolver = () => PrimaryState;
        LayoutReferenceConverter.ActiveLayoutsResolver = () => PrimaryState?.Layouts;

        PrimaryState?.Scripts?.SetNotificationService(this);

        PackageLoader.OnPackageLoadStarting += OnPackageLoadStartingHandler;
        PackageLoader.OnPackageLoadComplete += OnPackageLoadCompleteHandler;

        RefreshCommand = new AsyncDelegateCommand(RefreshHandler);
        ResetUserDataCommand = new DelegateCommand(ResetUserDataHandler);
        OpenPackOverrideFolderCommand = new DelegateCommand(OpenPackOverrideFolderHandler);
        ActivatePackCommand = new AsyncDelegateCommand(ActivatePackHandler);
        ShowPackageManagerCommand = new DelegateCommand(ShowPackManagerHandler);
        ExportPackageOverrideCommand = new DelegateCommand(ExportPackageOverrideHandler);
        SaveCommand = new AsyncDelegateCommand(SaveHandler, CanSave);
        SaveAsCommand = new AsyncDelegateCommand(SaveAsHandler, CanSave);
        OpenCommand = new AsyncDelegateCommand(OpenHandler);

        OpenPackageDocumentationCommand = new DelegateCommand(OpenPackageDocumentation, CanOpenPackageDocumentation);
        ResetLayoutScaleCommand = new DelegateCommand(ResetLayoutScale);

        ShowBroadcastViewCommand = new DelegateCommand(ShowBroadcastView);
        ShowDeveloperTerminalCommand = new DelegateCommand(ShowDeveloperTerminal);

        InstallPackageCommand = new DelegateCommand(InstallPackage);
        UninstallPackageCommand = new DelegateCommand(UninstallPackage, CanUninstallPackage);

        IconUtility.HttpImageLoaded += OnHttpImageLoaded;
    }

    bool _httpRefreshScheduled = false;

    void OnHttpImageLoaded(object? sender, EventArgs e)
    {
        if (_httpRefreshScheduled) return;
        _httpRefreshScheduled = true;
        Dispatcher.UIThread.Post(() =>
        {
            _httpRefreshScheduled = false;

            foreach (var game in PackageManager.Instance.AvailableGames)
            {
                if (game.Image != null && game.Image.ResolvedImage == null)
                {
                    var resolved = ImageReferenceService.Instance.ResolveImageReference(game.Image);
                    if (resolved != null)
                        game.Image.ResolvedImage = resolved;
                }
            }
        }, DispatcherPriority.Background);
    }

    bool mInitialized;
    public void Initialize()
    {
        if (mInitialized) return;
        mInitialized = true;

        ImageReferenceService.Instance.SyncMode = ApplicationSettings.Instance.NoAsyncImages;
        ImageReferenceService.Instance.Start();

        EmoTracker.Data.AutoTracking.AutoTrackingProviderRegistry.Instance.Register(new Providers.NWA.NwaProvider());
        EmoTracker.Data.AutoTracking.AutoTrackingProviderRegistry.Instance.Register(new Providers.SNI.SniProvider());

        StartApplicationServices();

        NotifyPropertyChanged("MainWindowTitle");
    }

    void ClosePackageInstance(PackageInstance pi)
    {
        if (pi == null) return;
        if (ReferenceEquals(pi, mActivePackageInstance))
            ActivePackageInstance = null;
        // Disposing closes the state's Lua, which belongs to the tracker thread.
        TrackerDispatch.Post(pi.Dispose);
    }

    // Leaves the tracker empty, as on a start without packs. PrimaryState falls back to the active package's
    // state, so that is cleared first, or views told about the change would still see the closing state.
    void CloseActivePackage()
    {
        TrackerState state = PrimaryState;
        if (state == null) { return; }

        ApplicationSettings.Instance.LastActivePackageVariant = null;
        ActivePackageInstance = null;
        PrimaryState = null;
        AcquireLayouts();
        CloseState(state);
    }

    public void CloseState(TrackerState state)
    {
        if (state == null) return;
        var pi = state.PackageInstance;
        if (pi == null)
        {
            TrackerDispatch.Post(state.Dispose);
            return;
        }
        ClosePackageInstance(pi);
    }

    void OnActivePackageMetadataChanged()
    {
        NotifyPropertyChanged(nameof(PrimaryState));
    }

    private void ShowBroadcastView(object obj) => MainWindow?.ShowBroadcastView();

    public BroadcastView BroadcastView => MainWindow?.BroadcastView;

    private void ShowDeveloperTerminal(object obj)
    {
        var mainWindow = (Application.Current?.ApplicationLifetime
            as IClassicDesktopStyleApplicationLifetime)?.MainWindow as MainWindow;
        mainWindow?.ShowDeveloperTerminal();
    }

    private async void InstallPackage(object obj)
    {
        var package = (PackageRepositoryEntry)obj;

        if (package.ExistingPackage != null)
        {
            DirectoryInfo packdir = new DirectoryInfo(package.ExistingPackage.OverridePath);

            if (packdir.Exists)
            {
                string msg = $"You have user overrides in place for {package.Name} which may cause issues after updating. Do you want to backup and disable your overrides prior to updating?";
                string caption = "Uninstall Package";
                bool? res = await DialogService.Instance.ShowYesNoCancelAsync(caption, msg);

                switch (res)
                {
                    case null:
                        return;

                    case false:
                        break;

                    case true:
                        BackupOverrideResult bores = package.BackupOverride();

                        switch (bores)
                        {
                            case BackupOverrideResult.Failed:
                                msg = $"Unable to backup {package.Name} overrides. Check to make sure that no other application is using the folder or you do not have a backup instance already. Canceling update";
                                caption = "Backup Failed";
                                await DialogService.Instance.ShowOKAsync(caption, msg);
                                return;

                            case BackupOverrideResult.Success:
                                break;
                        }
                        break;
                }
            }
        }

        bool firstPackage = !PackageManager.Instance.InstalledPackages.Any();
        bool wasActive = package.ExistingPackage != null && IsActivePackage(package.UID);
        string activeVariant = PrimaryState?.PackageInstance?.ActiveVariant?.UniqueId;

        if (!await package.InstallAsync()) { return; }

        GamePack installed = package.ExistingPackage;
        if (installed == null) { return; }

        if (wasActive)
        {
            await ActivatePackageFromUiAsync(installed, installed.FindVariant(activeVariant));
        }
        else if (firstPackage)
        {
            await ActivatePackageFromUiAsync(installed, null);
        }
    }

    private async void UninstallPackage(object obj)
    {
        var package = (PackageRepositoryEntry)obj;

        string msg = $"You are about to uninstall \"{package.Name}\". This will remove all the files associated with the package as well as the overrides. Do you wish to continue?";
        string caption = "Uninstall Package";
        bool res = await DialogService.Instance.ShowYesNoAsync(caption, msg);

        if (!res) { return; }

        bool wasActive = IsActivePackage(package.UID);
        UninstallResult ures = package.Uninstall();
        if (wasActive && ures != UninstallResult.FailedUninstall)
        {
            CloseActivePackage();
        }
        switch (ures)
        {
            case UninstallResult.Success:
                break;
            case UninstallResult.FailedUninstall:
                msg = $"Failed to uninstall \"{package.Name}\". Another application may be using its files.";
                caption = "Failed to Uninstall";
                await DialogService.Instance.ShowOKAsync(caption, msg);
                break;
            case UninstallResult.FailedOverrides:
                msg = $"Failed to remove \"{package.Name}\" overrides folder. You will need to remove it manually";
                caption = "Failed to Remove Overrides";
                await DialogService.Instance.ShowOKAsync(caption, msg);
                break;
        }
    }

    private bool CanUninstallPackage(object obj)
    {
        var package = (PackageRepositoryEntry)obj;
        return package?.ExistingPackage != null;
    }

    private void OpenPackOverrideFolderHandler(object obj)
    {
        if (ActiveGamePackage != null && !string.IsNullOrWhiteSpace(ActiveGamePackage.OverridePath))
        {
            try
            {
                Directory.CreateDirectory(ActiveGamePackage.OverridePath);
            }
            catch { }
            ;

            if (Directory.Exists(ActiveGamePackage.OverridePath))
                WindowService.Instance.OpenFolder(ActiveGamePackage.OverridePath);
            else
                PushMarkdownNotification(NotificationType.Error, string.Format(
                    @"### Cannot open override folder
Failed to find or create the active pack's override folder at `{0}`.",
                    ActiveGamePackage.OverridePath)
                );
        }
    }

    private void ExportPackageOverrideHandler(object obj)
    {
        if (ActiveGamePackage != null)
        {
            string filename = obj as string;
            if (!string.IsNullOrWhiteSpace(filename))
            {
                ActiveGamePackage.ExportUserOverride(filename);
            }
            else
            {
                OverrideExportDialog dialog = new OverrideExportDialog();
                _ = dialog.ShowDialog(
                    (Application.Current?.ApplicationLifetime as
                        IClassicDesktopStyleApplicationLifetime)?.MainWindow);
            }
        }
    }

    private void ShowPackManagerHandler(object obj)
    {
        PackageManagerWindow window = new PackageManagerWindow();
        _ = window.ShowDialog(
            (Application.Current?.ApplicationLifetime as
                IClassicDesktopStyleApplicationLifetime)?.MainWindow);

        WindowService.Instance.FocusMainWindow();
    }

    private async void RefreshHandler(object param, TaskCompletionSource<object> tcs)
    {
        WindowService.Instance.SetCursor(new Cursor(StandardCursorType.Wait));
        try
        {
            if (ApplicationSettings.Instance.PromptOnRefreshClose)
            {
                bool result = await DialogService.Instance.ShowYesNoAsync("Warning!", "Refreshing will cause you to lose all unsaved progress. Are you sure you want to refresh?", defaultYes: false);
                if (!result)
                    return;
            }

            await ReloadFromUiAsync();
            WindowService.Instance.FocusMainWindow();
        }
        finally
        {
            WindowService.Instance.SetCursor(new Cursor(StandardCursorType.Arrow));
            tcs?.TrySetResult(null);
        }
    }

    private async void ResetUserDataHandler(object param)
    {
        if (ActiveGamePackage != null)
        {
            if (ApplicationSettings.Instance.PromptOnRefreshClose)
            {
                bool result = await DialogService.Instance.ShowYesNoAsync("Warning!", "Clearing overrides will cause you to lose all unsaved progress. Are you sure you want to continue?", defaultYes: false);
                if (!result)
                    return;
            }

            ActiveGamePackage.ResetUserOverrides();
            await ReloadFromUiAsync();
        }

        WindowService.Instance.FocusMainWindow();
    }

    private async void ActivatePackHandler(object obj, TaskCompletionSource<object> tcs)
    {
        try
        {
            GamePack package = obj as GamePack;
            PackVariant variant = obj as PackVariant;

            if (variant != null)
                await ActivatePackageFromUiAsync(variant.Package, variant);
            else if (package != null)
                await ActivatePackageFromUiAsync(package, null);
        }
        finally
        {
            tcs?.TrySetResult(null);
        }
    }

        #region -- Visual Adjustments --

    int mMainLayoutScale = 100;
    [DependentProperty("MainLayoutScaleFactor")]
    public int MainLayoutScale
    {
        get { return mMainLayoutScale; }
        set
        {
            int filteredValue = Math.Min(Math.Max(value, 100), 500);
            SetProperty(ref mMainLayoutScale, filteredValue);
        }
    }

    public double MainLayoutScaleFactor
    {
        get { return mMainLayoutScale / 100.0; }
    }

    public void IncrementMainLayoutScale(int steps)
    {
        MainLayoutScale = MainLayoutScale + (steps * 10);
    }

    public void ResetLayoutScale(object obj = null)
    {
        MainLayoutScale = 100;
    }

        #endregion

        #region -- Save/Load --

    string mCurrentSavePath;

    private async void OpenHandler(object obj, TaskCompletionSource<object> tcs)
    {
        string defaultSaveDataPath = Path.Combine(UserDirectory.Path, "saves");

        string filename = await DialogService.Instance.OpenFileAsync("EmoTracker Lite Save File (*.json)|*.json", defaultSaveDataPath);
        if (filename != null)
        {
            string failure = await LoadSaveFileAsync(filename);
            if (failure != null)
            {
                await DialogService.Instance.ShowOKAsync(
                    "Failed to load save data...",
                    failure);
            }
            else
            {
                mCurrentSavePath = filename;
            }
        }

        tcs?.TrySetResult(null);
    }

    private bool CanSave(object obj)
    {
        return ActiveGamePackage != null;
    }

    private void SaveHandler(object obj, TaskCompletionSource<object> tcs)
    {
        if (!string.IsNullOrWhiteSpace(mCurrentSavePath))
        {
            SaveProgress(mCurrentSavePath);
            tcs?.TrySetResult(null);
        }
        else
        {
            SaveAsHandler(obj, tcs);
        }
    }

    private async void SaveAsHandler(object obj, TaskCompletionSource<object> tcs)
    {
        string defaultSaveDataPath = Path.Combine(UserDirectory.Path, "saves");

        try
        {
            if (!Directory.Exists(defaultSaveDataPath))
                Directory.CreateDirectory(defaultSaveDataPath);
        }
        catch
        {
            PushMarkdownNotification(NotificationType.Error, string.Format(
                @"### Failed to Save Progress
Failed to create the default save directory at ```{0}```.",
                defaultSaveDataPath)
            );
        }

        string filename = await DialogService.Instance.SaveFileAsync("EmoTracker Lite Save File (*.json)|*.json", defaultSaveDataPath);
        if (filename != null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(filename));
            SaveProgress(filename);
        }

        tcs?.TrySetResult(null);
    }

    EmoTracker.Data.Debugging.LuaDebugServer mLuaDebugServer;

    void StartApplicationServices()
    {
        if (!UserDirectory.IsDevMode) return;

        int port = EmoTracker.Data.Debugging.LuaDebugServer.DefaultPort;
        string portEnv = Environment.GetEnvironmentVariable("EMOTRACKER_DAP_PORT");
        if (!string.IsNullOrEmpty(portEnv) && int.TryParse(portEnv, out int envPort))
            port = envPort;

        EmoTracker.Data.Debugging.LuaDebuggee.Sink = message => Log.Info("{0}", message);

        try
        {
            mLuaDebugServer = new EmoTracker.Data.Debugging.LuaDebugServer(port);
            mLuaDebugServer.Start();
            Log.Info("[LuaDbg] DAP server listening on port {0}", port);
            if (EmoTracker.Data.Debugging.LuaDebuggee.sTrace)
                Log.Info("[LuaDbg] EMOTRACKER_DAP_TRACE is on, verbose tracing enabled");
        }
        catch (Exception e)
        {
            mLuaDebugServer = null;
            Log.Error(e, "[LuaDbg] Failed to start DAP server");
        }
    }

    public void StopApplicationServices()
    {
        PackageManager.Instance.CancelCatalogRefresh();
        TrackerDispatch.Post(EmoTracker.Data.AutoTracking.AutoTrackerConnection.Instance.Shutdown);
        try { mLuaDebugServer?.Stop(); } catch (Exception e) { Log.Warn("Lua debugger failed to stop: {0}", e); }
        mLuaDebugServer = null;
    }

    // Pack scripts run while saving, so the save happens on the tracker and reports back here.
    public void SaveProgress(string path)
    {
        if (!CanSave(null)) { return; }

        TrackerState? target = PrimaryState;
        if (target == null) { return; }

        TrackerRequests.Submit("Saving progress", target, () =>
        {
            bool saved = SaveOnTracker(target, path, out string? error);
            Dispatcher.UIThread.Post(() => ReportSave(path, saved, error));
        });
    }

    static bool SaveOnTracker(TrackerState target, string path, out string? error)
    {
        error = null;
        try
        {
            using (target.Activity.Begin("Saving progress"))
            {
                bool saved = target.SaveProgress(path);
                if (saved)
                {
                    target.MarkClean();
                }
                return saved;
            }
        }
        catch (Exception e)
        {
            error = e.Message;
            return false;
        }
    }

    void ReportSave(string path, bool saved, string? error)
    {
        if (!saved)
        {
            string failure = string.Format(
                @"### Failed to Save Progress
Failed to save progress to ```{0}```.

{1}",
                path,
                error
            );
            PushMarkdownNotification(NotificationType.Error, failure);
            return;
        }

        mCurrentSavePath = path;
        string success = string.Format(
            @"### Progress Saved
Successfully saved progress to ```{0}```",
            path
        );
        PushMarkdownNotification(NotificationType.Message, success);
    }

    // Returns why the file could not be restored, or null once it has been.
    internal async Task<string> LoadSaveFileAsync(string path)
    {
        if (IsPackageLoading) return "Another pack is still loading.";

        JObject root;
        try
        {
            root = await Task.Run(() =>
            {
                using var reader = new StreamReader(path);
                return (JObject)JToken.ReadFrom(new JsonTextReader(reader));
            });
        }
        catch (Exception e)
        {
            Log.Error("Failed to read save file {0}: {1}", path, e);
            return "The file could not be read: " + e.Message;
        }

        // Workspace files nest the tracker progress under "state".
        JObject saved = root.GetValue<string>("type") == "emotracker_workspace"
            ? root.GetValue<JObject>("state")
            : root;
        if (saved == null) return "The file does not contain a saved tracker.";

        string packageUID = saved.GetValue<string>("package_uid");
        if (string.IsNullOrWhiteSpace(packageUID)) return "The file does not name a pack.";

        var package = PackageManager.Instance.FindInstalledPackage(packageUID);
        if (package == null) return $"The pack \"{packageUID}\" is not installed.";

        if (!Version.TryParse(saved.GetValue<string>("package_version"), out var packVersion))
            return "The file does not record a valid pack version.";

        if (package.Version != packVersion)
            return $"It was saved with version {packVersion} of {package.DisplayName}, but version {package.Version} is installed.";

        string packageVariantUID = saved.GetValue<string>("package_variant_uid");
        var variant = package.FindVariant(packageVariantUID);
        if (!string.IsNullOrWhiteSpace(packageVariantUID) && variant == null)
            return $"{package.DisplayName} has no variant \"{packageVariantUID}\".";

        // Whether a save fits the pack is only known after restoring it, so it goes into a candidate state.
        bool loaded = await LoadAndActivateCandidateAsync(
            package,
            variant,
            $"save file {path}",
            null,
            (state, progress) =>
            {
                progress.Report("Restoring saved progress…");
                state.Scripts?.Output("Loading save game \"{0}\"", path);
                state.Scripts?.InvokeStandardCallback(StandardCallback.StartLoadingSaveFile);

                bool restored;
                try
                {
                    restored = state.LoadProgressFromJObject(saved);
                }
                finally
                {
                    state.Scripts?.InvokeStandardCallback(StandardCallback.FinishLoadingSaveFile);
                    state.Scripts?.InvokeStandardCallback(StandardCallback.PackReady);
                }

                if (!restored)
                    throw new InvalidDataException("The saved tracker state could not be restored.");

                state.Scripts?.Output("Finished loading save game \"{0}\"", path);
            },
            state => TrackerDispatch.Post(state.MarkClean));

        return loaded ? null : "The saved data does not match the contents of the installed pack.";
    }

        #endregion

        #region -- Assistance --

    private bool CanOpenPackageDocumentation(object obj = null)
    {
        if (ActiveGamePackage != null)
        {
            PackageRepositoryEntry entry = PackageManager.Instance.FindRepositoryEntry(ActiveGamePackage.UniqueId);
            if (entry != null && !string.IsNullOrWhiteSpace(entry.DocumentationURL))
                return true;
        }

        return false;
    }

    private void OpenPackageDocumentation(object obj = null)
    {
        if (ActiveGamePackage != null)
        {
            PackageRepositoryEntry entry = PackageManager.Instance.FindRepositoryEntry(ActiveGamePackage.UniqueId);
            if (entry != null && !string.IsNullOrWhiteSpace(entry.DocumentationURL))
                WindowService.Instance.OpenUrl(entry.DocumentationURL);
        }
    }

        #endregion

#region -- ICodeProvider --

    private void GetFilteredCodeAndProvider(ref string code, out ICodeProvider provider)
    {
        var ps = PrimaryState;
#pragma warning disable CS0618 // legacy fallback before pack-load
        provider = (ICodeProvider)ps?.Items;
#pragma warning restore CS0618

        if (code.StartsWith("@"))
        {
            code = code.Substring(1, code.Length - 1);
#pragma warning disable CS0618 // legacy fallback before pack-load
            provider = (ICodeProvider)ps?.Locations;
#pragma warning restore CS0618
        }
        else if (code.StartsWith("$"))
        {
            code = code.Substring(1, code.Length - 1);
#pragma warning disable CS0618 // legacy fallback before pack-load
            provider = (ICodeProvider)(ps?.Scripts as ScriptManager);
#pragma warning restore CS0618
        }
    }

    public object FindObjectForCode(string code)
    {
        ICodeProvider provider;
        GetFilteredCodeAndProvider(ref code, out provider);

        return provider.FindObjectForCode(code);
    }

    public uint ProviderCountForCode(string code, out AccessibilityLevel maxAccessibility)
    {
        ICodeProvider provider;
        GetFilteredCodeAndProvider(ref code, out provider);

        return provider.ProviderCountForCode(code, out maxAccessibility);
    }

#endregion

#region -- Package Load --

    internal async Task ReloadFromUiAsync()
    {
        var pi = PrimaryState?.PackageInstance;
        var package = pi?.GamePackage;
        if (package == null || IsPackageLoading) return;

        ExpireAllNotifications();
        await LoadAndActivateCandidateAsync(
            package,
            pi.ActiveVariant,
            $"package {package.UniqueId} during refresh",
            $"### Couldn't refresh tracker\n\n`{package.DisplayName}` could not be reloaded.");
    }

    public void ActivatePackage(GamePack package, PackVariant variant = null)
    {
        if (package == null) return;

        variant = SelectPackageVariant(package, variant);

        var pi = GetOrCreatePackageInstance(package, variant);

        _ = ActivateLoadedPackageAsync(package, variant, pi);
    }

    internal async Task ActivatePackageFromUiAsync(GamePack package, PackVariant variant)
    {
        if (package == null || IsPackageLoading) return;

        variant = SelectPackageVariant(package, variant);
        var current = mActivePackageInstance;
        if (current != null
            && ReferenceEquals(current.GamePackage, package)
            && ReferenceEquals(current.ActiveVariant, variant))
        {
            await ActivateLoadedPackageAsync(package, variant, current);
            return;
        }

        await LoadAndActivateCandidateAsync(
            package,
            variant,
            $"package {package.UniqueId}",
            $"### Couldn't load package\n\n`{package.DisplayName}` could not be loaded.");
    }

    async Task<bool> LoadAndActivateCandidateAsync(
        GamePack package,
        PackVariant variant,
        string logContext,
        string failureNotification,
        Action<TrackerState, IProgress<string>> restoreState = null,
        Action<TrackerState> afterActivation = null)
    {
        if (package == null || IsPackageLoading) return false;

        IsPackageLoading = true;
        PackageLoadStatus = "Preparing tracker…";
        EmoTracker.Data.Settings.ApplicationColors.Instance.LoadColors();

        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

        PackageInstance candidate = null;
        try
        {
            var progress = new Progress<string>(status => PackageLoadStatus = status);
            candidate = await Task.Run(() => new PackageInstance(package, variant));
            await Dispatcher.UIThread.InvokeAsync(
                () => PackageLoader.RaiseCandidateLoadStarting(candidate.State, package, variant));

            var candidateToLoad = candidate;
            await Task.Run(() =>
            {
                PackageLoader.LoadCandidateInto(
                    candidateToLoad.State,
                    package,
                    variant,
                    progress,
                    suspendPackReadyEvent: restoreState != null);
                restoreState?.Invoke(candidateToLoad.State, progress);
            });

            PackageLoadStatus = "Building interface…";
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            await LoadPhaseTiming.TimeAsync("UI activation (total)", async () =>
            {
                await ActivateLoadedPackageAsync(package, variant, candidate, firePackageLoadedFanout: false);
                LoadPhaseTiming.Time("afterActivation", () => afterActivation?.Invoke(candidate.State));
                PackageLoader.RaiseCandidateLoadComplete(candidate.State, package, variant);
            });

            // Assigning PrimaryState only invalidates measure. Avalonia runs the
            // measure pass on a later frame, so dropping the overlay here would
            // uncover a UI that is about to stall building the tracker.
            await LoadPhaseTiming.TimeAsync("waiting out first layout pass", () =>
                Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background).GetTask());

            candidate = null;
            return true;
        }
        catch (Exception e)
        {
            candidate?.Dispose();
            Log.Error("Failed to load {0}: {1}", logContext, e);
            if (!string.IsNullOrWhiteSpace(failureNotification))
                PushMarkdownNotification(NotificationType.Error, failureNotification);
            return false;
        }
        finally
        {
            PackageLoadStatus = null;
            IsPackageLoading = false;
            LoadPhaseTiming.Mark("overlay dismissed");
        }
    }

    static PackVariant SelectPackageVariant(GamePack package, PackVariant variant)
    {
        if (variant != null && package.AvailableVariants != null
            && !package.AvailableVariants.Contains(variant))
        {
            variant = null;
        }
        if (variant == null && package.AvailableVariants != null)
            variant = package.AvailableVariants.FirstOrDefault();
        return variant;
    }

    async Task ActivateLoadedPackageAsync(
        GamePack package,
        PackVariant variant,
        PackageInstance pi,
        bool firePackageLoadedFanout = true)
    {

        ApplicationSettings.Instance.LastActivePackage = package.UniqueId;
        ApplicationSettings.Instance.LastActivePackageVariant = variant?.UniqueId;
        LoadPhaseTiming.Time("RefreshActiveState", () => PackageManager.Instance.RefreshActiveState());

        TrackerState primary = null;
        LoadPhaseTiming.Time("PackageInstance.Publish", () => primary = pi.Publish(package.UniqueId));
        // Views bind as soon as PrimaryState changes, so the copies are filled first.
        await LoadPhaseTiming.TimeAsync("seeding UI copies", () => TrackerCopies.AttachAsync(primary));

        ActivePackageInstance = pi;

        var oldState = mPrimaryState;
        LoadPhaseTiming.Time("PrimaryState assign (layout rebuild)", () => PrimaryState = primary);
        // Posted before the previous state closes, so the connection moves over instead of being dropped.
        TrackerDispatch.Post(() => EmoTracker.Data.AutoTracking.AutoTrackerConnection.Instance.Use(primary.AutoTracker));
        // Re-activating the pack that is already open hands back the same
        // state; tearing it down here would dispose the live one.
        if (oldState != null && !ReferenceEquals(oldState, primary))
            LoadPhaseTiming.Time("CloseState (previous pack)", () => CloseState(oldState));

        if (firePackageLoadedFanout)
            FirePackageLoadedFanout(primary);
    }

    public PackageInstance GetOrCreatePackageInstance(GamePack package, PackVariant variant)
    {
        if (package == null) throw new ArgumentNullException(nameof(package));

        var current = mActivePackageInstance;
        if (current != null
            && ReferenceEquals(current.GamePackage, package)
            && ReferenceEquals(current.ActiveVariant, variant))
        {
            return current;
        }

        var pi = new PackageInstance(package, variant);
        PackageLoader.LoadInto(pi.State, package, variant);
        return pi;
    }

    public bool IsActivePackage(string uniqueId) => PrimaryState?.IsActivePackage(uniqueId) ?? false;

    public GamePack ActiveGamePackage => PrimaryState?.PackageInstance?.GamePackage;

    public PackVariant ActiveGamePackageVariant => PrimaryState?.PackageInstance?.ActiveVariant;

    public string DisabledImageFilterSpec => PrimaryState?.DisabledImageFilterSpec ?? "grayscale, dim";

    public bool AllowResize => PrimaryState?.AllowResize ?? true;

    public event EventHandler PackageLoadStarting;

    public event EventHandler PackageLoadComplete;

    public async Task<(bool, string)> LoadDefaultPackageAsync()
    {
        IsPackageLoading = true;
        PackageLoadStatus = "Scanning installed packs…";
        try
        {
            await PackageManager.Instance.InitializeAsync();
        }
        catch (Exception e)
        {
            Log.Error("Failed to initialize installed packages: {0}", e);
            return (false, "### Installed packages could not be scanned");
        }
        finally
        {
            PackageLoadStatus = null;
            IsPackageLoading = false;
        }

        string loadpack = string.IsNullOrEmpty(ApplicationSettings.Instance.CommandLinePackage)
            ? ApplicationSettings.Instance.LastActivePackage
            : ApplicationSettings.Instance.CommandLinePackage;
        string loadvar = string.IsNullOrEmpty(ApplicationSettings.Instance.CommandLinePackageVariant)
            ? ApplicationSettings.Instance.LastActivePackageVariant
            : ApplicationSettings.Instance.CommandLinePackageVariant;

        var package = PackageManager.Instance.FindInstalledPackage(loadpack);
        if (package == null)
            return (true, string.Empty);

        PackVariant variant = null;
        bool found = false;
        if (package.AvailableVariants != null)
        {
            if (!string.IsNullOrWhiteSpace(loadvar))
            {
                foreach (var v in package.AvailableVariants)
                {
                    if (string.Equals(v.UniqueId, loadvar, StringComparison.Ordinal))
                    {
                        variant = v;
                        found = true;
                        break;
                    }
                }
            }
            if (variant == null)
                variant = package.AvailableVariants.FirstOrDefault();
        }

        bool loaded = await LoadAndActivateCandidateAsync(
            package,
            variant,
            $"default package {package.UniqueId}",
            $"### Couldn't load package\n\n`{package.DisplayName}` could not be loaded.");
        if (!loaded)
            return (false, $"### Package {loadpack} could not be loaded");

        if (!found && !string.IsNullOrWhiteSpace(loadvar))
        {
            if (variant != null)
                return (false, $"### Package Variant {loadvar} not found, loading default variant `{variant.UniqueId}` for {loadpack}");
            return (false, $"### Package Variant {loadvar} not found, loading default pack for {loadpack}");
        }
        return (true, string.Empty);
    }

    private void OnPackageLoadStartingHandler(object sender, PackageLoader.PackageLoadEventArgs e)
    {
        mCurrentSavePath = null;

        NotifyPropertyChanged("MainWindowTitle");
        mPreviousNotifications.Clear();

        OpenPackageDocumentationCommand.RaiseCanExecuteChanged();

        PackageLoadStarting?.Invoke(this, EventArgs.Empty);
    }
    private void OnPackageLoadCompleteHandler(object sender, PackageLoader.PackageLoadEventArgs e)
    {
        var target = e.Target;
        if (target?.PackageInstance != null && !target.PackageInstance.IsPublished)
            return;

        FirePackageLoadedFanout(target);
    }

    void FirePackageLoadedFanout(TrackerState loadedState = null)
    {
        AcquireLayouts();

        OnActivePackageMetadataChanged();

        if (loadedState != null)
        {
            TrackerDispatch.Post(loadedState.MarkClean);
        }

        OpenPackageDocumentationCommand.RaiseCanExecuteChanged();

        WindowService.Instance.FocusMainWindow();

        PackageLoadComplete?.Invoke(this, EventArgs.Empty);
    }
    public void AcquireLayouts()
    {
        LayoutManager layouts = PrimaryState?.Layouts;
#pragma warning disable CS0618 // legacy fallback if AcquireLayouts is called pre-RebindActivePackageInstanceFromSingletons
        layouts ??= Instance?.PrimaryState?.Layouts;
#pragma warning restore CS0618
        mLegacyBroadcastLayout = null;
        try
        {
            TrackerLayout = layouts?.FindLayout("tracker_default");
            TrackerHorizontalLayout = layouts?.FindLayout("tracker_horizontal");
            TrackerVerticalLayout = layouts?.FindLayout("tracker_vertical");
            TrackerCaptureItemLayout = layouts?.FindLayout("tracker_capture_item");
        }
        catch (Exception)
        {
        }

        try
        {
            if ((TrackerLayout == null && TrackerHorizontalLayout == null && TrackerVerticalLayout == null))
            {
                layouts?.LegacyLoad(ActiveGamePackage);

                TrackerLayout = layouts?.FindLayout("tracker_default");
                TrackerHorizontalLayout = layouts?.FindLayout("tracker_horizontal");
                TrackerVerticalLayout = layouts?.FindLayout("tracker_vertical");
                TrackerCaptureItemLayout = layouts?.FindLayout("tracker_capture_item");
            }
        }
        catch (Exception)
        {
        }

        try
        {
            if (BroadcastLayout == null)
            {
                var primary = PrimaryState;
                var legacy = new Layout();
                legacy.OwnerState = primary;
                var primaryScripts = primary?.Scripts;
                primaryScripts?.OutputWarning("Loading legacy broadcast layout data");
                using (new LoggingBlock(primaryScripts))
                {
                    if (ActiveGamePackage != null)
                        legacy.Load(ActiveGamePackage.Open("broadcast_layout.json", primary?.PackageInstance?.ActiveVariant), ActiveGamePackage);
                }
                mLegacyBroadcastLayout = legacy;
            }
        }
        catch (Exception)
        {
        }

        RefreshBroadcastLayout();
    }

#endregion

#region -- Package Manager Views & Filtering --

    public enum AvailablePackageViewFilterType
    {
        All,
        Installed,
        InstalledAndHasUpdate
    }

    AvailablePackageViewFilterType mAvailablePackagesViewFilter = AvailablePackageViewFilterType.All;
    public AvailablePackageViewFilterType AvailablePackageViewFilter
    {
        get { return mAvailablePackagesViewFilter; }
        set
        {
            if (SetProperty(ref mAvailablePackagesViewFilter, value))
            {
                RefreshPackageCollectionView();
            }
        }
    }

    DelegateCommand mSetAvailablePackageViewFilterCommand;
    public DelegateCommand SetAvailablePackageViewFilterCommand
    {
        get { return mSetAvailablePackageViewFilterCommand; }
    }

    public void SetAvailablePackageViewFilter(object param)
    {
        try
        {
            AvailablePackageViewFilterType result;
            if (Enum.TryParse<AvailablePackageViewFilterType>(param.ToString(), out result))
            {
                AvailablePackageViewFilter = result;
            }
        }
        catch
        {
        }
    }

    readonly ObservableCollection<object> _availablePackageRows = [];

    public IEnumerable<object> AvailablePackageRows => _availablePackageRows;

    List<PackageGroup> BuildAvailablePackageGroups()
    {
        List<PackageRepositoryEntry> entries =
            (PackageManager.Instance.AvailablePackages ?? Enumerable.Empty<PackageRepositoryEntry>()).ToList();
        var repositoryUids = new HashSet<string>(entries.Select(e => e.UID), StringComparer.OrdinalIgnoreCase);
        entries.AddRange((PackageManager.Instance.InstalledPackages ?? Enumerable.Empty<GamePack>())
            .Where(p => !repositoryUids.Contains(p.UniqueId))
            .Select(PackageRepositoryEntry.FromInstalledPackage));
        entries = entries.Where(e => PackageFilter(e)).ToList();

        entries.Sort((a, b) =>
        {
            PackageManager.Game x = PackageManager.Instance.FindGame(a.Game);
            PackageManager.Game y = PackageManager.Instance.FindGame(b.Game);

            if (x != null && x.Key.Equals("Other", StringComparison.OrdinalIgnoreCase)) { return 1; }
            if (y != null && y.Key.Equals("Other", StringComparison.OrdinalIgnoreCase)) { return -1; }

            int result = (x?.SeriesPriority ?? 0).CompareTo(y?.SeriesPriority ?? 0);
            if (result != 0) { return result; }
            result = CompareStringOrdinal(x?.Series, y?.Series);
            if (result != 0) { return result; }
            result = (x?.Priority ?? 0).CompareTo(y?.Priority ?? 0);
            if (result != 0) { return result; }
            result = CompareStringOrdinal(x?.Name, y?.Name);
            if (result != 0) { return result; }
            result = ComparePreferBool(a.Flags.HasFlag(PackageFlags.Official), b.Flags.HasFlag(PackageFlags.Official));
            if (result != 0) { return result; }
            result = ComparePreferBool(a.Flags.HasFlag(PackageFlags.Featured), b.Flags.HasFlag(PackageFlags.Featured));
            if (result != 0) { return result; }
            return CompareStringOrdinal(a.Author, b.Author);
        });

        return entries
            .GroupBy(e => PackageGroupName(e.Game))
            .Select(g => new PackageGroup(g.Key, g, PackageManager.Instance.FindGame(g.Key)))
            .ToList();
    }

    static string PackageGroupName(string gameName)
    {
        PackageManager.Game game = PackageManager.Instance.FindGame(gameName);
        return game == PackageManager.Instance.DefaultGame && !string.IsNullOrWhiteSpace(gameName)
            ? gameName
            : game.Name;
    }

    private static int CompareStringOrdinal(string x, string y)
    {
        if (!string.IsNullOrWhiteSpace(x) && string.IsNullOrWhiteSpace(y)) return -1;
        if (string.IsNullOrWhiteSpace(x) && !string.IsNullOrWhiteSpace(y)) return 1;
        return string.CompareOrdinal(x, y);
    }

    private static int ComparePreferBool(bool x, bool y)
    {
        if (x && !y) return -1;
        if (!x && y) return 1;
        return 0;
    }

    public IEnumerable<GamePack> InstalledPackagesView =>
        PackageManager.Instance.InstalledPackages ?? Enumerable.Empty<GamePack>();

    public IEnumerable<InstalledPackageGroup> InstalledPackagesGroupedView
    {
        get
        {
            var packages = (PackageManager.Instance.InstalledPackages ?? Enumerable.Empty<GamePack>()).ToList();

            packages.Sort((a, b) =>
            {
                var x = PackageManager.Instance.FindGame(a.Game);
                var y = PackageManager.Instance.FindGame(b.Game);

                if (x != null && x.Key.Equals("Other", StringComparison.OrdinalIgnoreCase))
                    return 1;
                if (y != null && y.Key.Equals("Other", StringComparison.OrdinalIgnoreCase))
                    return -1;

                int result = CompareStringOrdinal(x?.Series, y?.Series);
                if (result != 0) return result;

                result = (x?.SeriesPriority ?? 0).CompareTo(y?.SeriesPriority ?? 0);
                if (result != 0) return result;

                result = (x?.Priority ?? 0).CompareTo(y?.Priority ?? 0);
                if (result != 0) return result;

                result = CompareStringOrdinal(x?.Name, y?.Name);
                if (result != 0) return result;

                return CompareStringOrdinal(a.Author, b.Author);
            });

            return packages
                .GroupBy(p => PackageGroupName(p.Game))
                .Select(g => new InstalledPackageGroup(g.Key, g));
        }
    }

    public class InstalledPackageGroup
    {
        public string Name { get; }
        public IEnumerable<GamePack> Items { get; }
        public InstalledPackageGroup(string name, IEnumerable<GamePack> items)
        {
            Name = name;
            Items = items;
        }
    }

    public class PackageGroup
    {
        public string Name { get; }
        public IEnumerable<PackageRepositoryEntry> Items { get; }
        public PackageManager.Game Game { get; }
        public PackageGroup(string name, IEnumerable<PackageRepositoryEntry> items, PackageManager.Game game = null)
        {
            Name = name;
            Items = items;
            Game = game;
        }
    }

    void InitializePackageManagerViews()
    {
        mSetAvailablePackageViewFilterCommand = new DelegateCommand(new Action<object>(SetAvailablePackageViewFilter));

        PackageManager.Instance.OnInstalledPackagesChanged += PackageManager_OnInstalledPackagesChanged;
        PackageManager.Instance.OnRepositoryUpdated += PackageManager_OnRepositoryUpdated;
    }

    private void PackageManager_OnRepositoryUpdated(object sender, PackageRepository e)
    {
        OpenPackageDocumentationCommand.RaiseCanExecuteChanged();
        RefreshPackageCollectionView();
        NotifyPropertyChanged(nameof(InstalledPackagesGroupedView));
    }

    private void PackageManager_OnInstalledPackagesChanged(object sender, EventArgs e)
    {
        RefreshPackageCollectionView();
        NotifyPropertyChanged(nameof(InstalledPackagesView));
        NotifyPropertyChanged(nameof(InstalledPackagesGroupedView));
    }

    private string mPackFilterText;
    public string PackFilterText
    {
        get { return mPackFilterText; }
        set
        {
            if (SetProperty(ref mPackFilterText, value))
            {
                RefreshPackageCollectionView();
            }
        }
    }

    void RefreshPackageCollectionView()
    {
        List<PackageGroup> desired = BuildAvailablePackageGroups();
        Dictionary<string, PackageListHeader> existingHeaders = _availablePackageRows
            .OfType<PackageListHeader>()
            .GroupBy(h => h.Name ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var rows = new List<object>();

        foreach (PackageGroup group in desired)
        {
            string key = group.Name ?? string.Empty;
            if (!existingHeaders.TryGetValue(key, out PackageListHeader? header))
            {
                header = new PackageListHeader(group.Name, group.Game);
            }
            else
            {
                header.Game = group.Game;
            }

            rows.Add(header);
            rows.AddRange(group.Items);
        }

        ReconcileCollection(_availablePackageRows, rows);
    }

    static void ReconcileCollection<T>(ObservableCollection<T> target, IEnumerable<T> desiredItems)
    {
        List<T> desired = desiredItems.ToList();
        for (int i = target.Count - 1; i >= 0; --i)
        {
            if (!desired.Contains(target[i]))
            {
                target.RemoveAt(i);
            }
        }
        for (int i = 0; i < desired.Count; ++i)
        {
            T item = desired[i];
            int current = target.IndexOf(item);
            if (current < 0)
            {
                target.Insert(i, item);
            }
            else if (current != i)
            {
                target.Move(current, i);
            }
        }
    }

    private bool PackageFilter(object obj)
    {
        PackageRepositoryEntry entry = obj as PackageRepositoryEntry;
        bool bAccept = true;

        if (!string.IsNullOrWhiteSpace(PackFilterText))
        {
            string filterText = PackFilterText.ToLower();
            bAccept = false;

            if (entry != null)
            {
                PackageManager.Game game = PackageManager.Instance.FindGame(entry.Game);

                bAccept = (!string.IsNullOrWhiteSpace(entry.Name) && entry.Name.ToLower().Contains(filterText)) ||
                    (!string.IsNullOrWhiteSpace(game.Name) && game.Name.ToLower().Contains(filterText)) ||
                    (!string.IsNullOrWhiteSpace(game.Series) && game.Series.ToLower().Contains(filterText)) ||
                    (!string.IsNullOrWhiteSpace(entry.Author) && entry.Author.ToLower().Contains(filterText)) ||
                    (entry.Flags.ToString().ToLower().Contains(filterText));
            }
        }

        if (bAccept)
        {
            switch (AvailablePackageViewFilter)
            {
                case AvailablePackageViewFilterType.Installed:
                    {
                        switch (entry.Status)
                        {
                            case PackageRepositoryEntry.PackageStatus.Installed:
                            case PackageRepositoryEntry.PackageStatus.UpdateAvailable:
                                break;

                            default:
                                bAccept = false;
                                break;
                        }
                    }
                    break;

                case AvailablePackageViewFilterType.InstalledAndHasUpdate:
                    {
                        switch (entry.Status)
                        {
                            case PackageRepositoryEntry.PackageStatus.UpdateAvailable:
                                break;

                            default:
                                bAccept = false;
                                break;
                        }
                    }
                    break;
            }
        }

        return bAccept;
    }

#region -- Package Sort Functions --

    private class RepoEntryGameNameSort : IComparer
    {
        public int Compare(object _x, object _y)
        {
            PackageRepositoryEntry xEntry = (PackageRepositoryEntry)_x;
            PackageRepositoryEntry yEntry = (PackageRepositoryEntry)_y;

            PackageManager.Game x = PackageManager.Instance.FindGame(xEntry.Game);
            PackageManager.Game y = PackageManager.Instance.FindGame(yEntry.Game);

            if (x.Key.Equals("Other", StringComparison.OrdinalIgnoreCase))
                return 1;

            if (y.Key.Equals("Other", StringComparison.OrdinalIgnoreCase))
                return -1;

            int result;

            result = CompareInt(x.SeriesPriority, y.SeriesPriority);
            if (result != 0)
                return result;

            result = CompareString(x.Series, y.Series);
            if (result != 0)
                return result;

            result = CompareInt(x.Priority, y.Priority);
            if (result != 0)
                return result;

            result = CompareString(x.Name, y.Name);
            if (result != 0)
                return result;

            result = ComparePreferredBool(xEntry.Flags.HasFlag(PackageFlags.Official), yEntry.Flags.HasFlag(PackageFlags.Official));
            if (result != 0)
                return result;

            result = ComparePreferredBool(xEntry.Flags.HasFlag(PackageFlags.Featured), yEntry.Flags.HasFlag(PackageFlags.Featured));
            if (result != 0)
                return result;

            result = CompareString(xEntry.Author, yEntry.Author);
            if (result != 0)
                return result;

            return 0;
        }

        private int ComparePreferredBool(bool x, bool y)
        {
            if (x && !y)
                return -1;

            if (!x && y)
                return 1;

            return 0;
        }

        int CompareInt(int x, int y)
        {
            return x.CompareTo(y);
        }

        int CompareString(string x, string y)
        {
            if (!string.IsNullOrWhiteSpace(x) && string.IsNullOrWhiteSpace(y))
                return -1;

            if (string.IsNullOrWhiteSpace(x) && !string.IsNullOrWhiteSpace(y))
                return 1;

            return string.CompareOrdinal(x, y);
        }
    }

    private class GameNameSort : IComparer
    {
        public int Compare(object _x, object _y)
        {
            GamePack xEntry = (GamePack)_x;
            GamePack yEntry = (GamePack)_y;

            PackageManager.Game x = PackageManager.Instance.FindGame(xEntry.Game);
            PackageManager.Game y = PackageManager.Instance.FindGame(yEntry.Game);

            if (x.Key.Equals("Other", StringComparison.OrdinalIgnoreCase))
                return 1;

            if (y.Key.Equals("Other", StringComparison.OrdinalIgnoreCase))
                return -1;

            int result;

            result = CompareString(x.Series, y.Series);
            if (result != 0)
                return result;

            result = CompareInt(x.SeriesPriority, y.SeriesPriority);
            if (result != 0)
                return result;

            result = CompareInt(x.Priority, y.Priority);
            if (result != 0)
                return result;

            result = CompareString(x.Name, y.Name);
            if (result != 0)
                return result;

            result = CompareString(xEntry.Author, yEntry.Author);
            if (result != 0)
                return result;

            return x.Name.CompareTo(y.Name);
        }

        int CompareInt(int x, int y)
        {
            return x.CompareTo(y);
        }

        int CompareString(string x, string y)
        {
            if (!string.IsNullOrWhiteSpace(x) && string.IsNullOrWhiteSpace(y))
                return -1;

            if (string.IsNullOrWhiteSpace(x) && !string.IsNullOrWhiteSpace(y))
                return 1;

            return string.CompareOrdinal(x, y);
        }
    }

        #endregion

        #region -- Notification Service --

    ObservableCollection<Notification> mPreviousNotifications = new ObservableCollection<Notification>();
    public IEnumerable<Notification> PreviousNotifications
    {
        get { return mPreviousNotifications; }
    }

    ObservableCollection<Notification> mNotifications = new ObservableCollection<Notification>();
    public IEnumerable<Notification> Notifications
    {
        get { return mNotifications; }
    }

    public bool HasPendingNotifications
    {
        get { return mNotifications.Count > 0; }
    }

    Timer mNotificationUpdateTimer;

    void InitializeNotifications()
    {
        mNotificationUpdateTimer = new Timer(500);
        mNotificationUpdateTimer.Elapsed += (s, e) => Dispatch.BeginInvoke(() => NotificationExpirationTimer_Tick(s, e));
        mNotificationUpdateTimer.AutoReset = true;
        mNotificationUpdateTimer.Start();
        mNotifications.CollectionChanged += Notifications_CollectionChanged;
    }

    void ExpireAllNotifications()
    {
        foreach (Notification n in mNotifications)
        {
            n.Expired = true;
        }
    }

    private void NotificationExpirationTimer_Tick(object sender, EventArgs e)
    {
        List<Notification> toRemove = new List<Notification>();
        DateTime now = DateTime.Now;

        foreach (Notification n in mNotifications)
        {
            if (n.ExpirationTime <= now || n.Expired)
            {
                n.Expired = true;

                if (now - n.ExpirationTime > TimeSpan.FromSeconds(2) && !toRemove.Contains(n))
                {
                    toRemove.Add(n);
                }
            }
        }

        foreach (Notification n in toRemove)
        {
            mNotifications.Remove(n);
        }
    }

    private void OnNotificationForceExpired(object sender, EventArgs e)
    {
        if (sender is Notification n)
        {
            n.ForceExpired -= OnNotificationForceExpired;
            mNotifications.Remove(n);
        }
    }

    private void Notifications_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
    {
        NotifyPropertyChanged("HasPendingNotifications");
    }

    public void PushMarkdownNotification(NotificationType type, string markdown, int timeout = -1)
    {
        if (!string.IsNullOrWhiteSpace(markdown))
        {
            Dispatch.BeginInvoke(() =>
            {
                MarkdownNotification notification = new MarkdownNotification(timeout)
                {
                    Markdown = markdown,
                    Type = type
                };

                while (mPreviousNotifications.Count >= 10)
                {
                    mPreviousNotifications.RemoveAt(9);
                }

                notification.ForceExpired += OnNotificationForceExpired;
                mPreviousNotifications.Insert(0, notification);
                mNotifications.Insert(0, notification);
            });
        }
    }

#endregion

#endregion
}
