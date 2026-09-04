#nullable enable annotations
using Avalonia;
using Avalonia.Controls;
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
using EmoTracker.Extensions;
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

public class ApplicationModel : ObservableSingleton<ApplicationModel>, ICodeProvider, INotificationService, IApplicationContext
{
    public AsyncDelegateCommand RefreshCommand { get; private set; }
    public DelegateCommand ResetUserDataCommand { get; private set; }
    public DelegateCommand OpenPackOverrideFolderCommand { get; private set; }
    public DelegateCommand ActivatePackCommand { get; private set; }
    public DelegateCommand ShowPackageManagerCommand { get; private set; }
    public DelegateCommand ExportPackageOverrideCommand { get; private set; }
    public DelegateCommand ShowBroadcastViewCommand { get; private set; }
    public DelegateCommand ShowDeveloperTerminalCommand { get; private set; }

    public AsyncDelegateCommand SaveCommand { get; private set; }
    public AsyncDelegateCommand SaveAsCommand { get; private set; }
    public AsyncDelegateCommand OpenCommand { get; private set; }

    public AsyncDelegateCommand SaveAllCommand { get; private set; }

    public DelegateCommand OpenPackageDocumentationCommand { get; private set; }

    public DelegateCommand ResetLayoutScaleCommand { get; private set; }

    public DelegateCommand InstallPackageCommand { get; private set; }

    public DelegateCommand UninstallPackageCommand { get; private set; }

    // BroadcastLayout is lazy-initialized in AcquireLayouts so its
    // OwnerState can be stamped to the live primary state at the time
    // of construction — rather than constructed null-state at field-
    // initializer time before any state exists.
    Layout mTrackerLayout;

    readonly ObservableCollection<PackageInstance> mPackageInstances = [];

    public ObservableCollection<PackageInstance> PackageInstances => mPackageInstances;

    readonly ObservableCollection<WindowContext> mWindows = [];
    public ObservableCollection<WindowContext> Windows => mWindows;

    WindowContext mCurrentlyActiveWindowContext;
    /// <summary>
    /// The most recently focused window's context, or null
    /// if no window is yet active. Updated by the window's
    /// <c>Activated</c> handler.
    /// </summary>
    public WindowContext CurrentlyActiveWindowContext
    {
        get { return mCurrentlyActiveWindowContext; }
        internal set
        {
            var prev = mCurrentlyActiveWindowContext;
            if (SetProperty(ref mCurrentlyActiveWindowContext, value))
            {
                // Phase 7 XAML migration: PrimaryState is dynamic (it
                // tracks CurrentlyActiveWindowContext.ActiveState). When
                // the active window changes, PrimaryState changes too —
                if (prev != null)
                    prev.PropertyChanged -= OnActiveWindowContextPropertyChanged;
                if (value != null)
                    value.PropertyChanged += OnActiveWindowContextPropertyChanged;
                NotifyPropertyChanged(nameof(PrimaryState));
                PersistLastActivePackage();
            }
        }
    }

    void OnActiveWindowContextPropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WindowContext.ActiveState))
        {
            NotifyPropertyChanged(nameof(PrimaryState));
            PersistLastActivePackage();
        }
    }

    void PersistLastActivePackage()
    {
        var state = mCurrentlyActiveWindowContext?.ActiveState;
        var pi = state?.PackageInstance;
        var pkg = pi?.GamePackage;
        if (pkg == null) return;

        var settings = ApplicationSettings.Instance;
        settings.LastActivePackage = pkg.UniqueID;
        settings.LastActivePackageVariant = pi.ActiveVariant?.UniqueID;
    }

    // Phase 7.6: register a window's context. Called by the
    // TrackerWindow during ctor. Triggers per-window extension
    // attach via ExtensionManager.
    internal void RegisterWindow(WindowContext ctx)
    {
        if (ctx == null) return;
        if (!mWindows.Contains(ctx))
        {
            mWindows.Add(ctx);
            // Allocate this window's IWindowExtension instances.
            ExtensionManager.Instance.OnWindowRegistered(ctx);
        }
    }

    internal void UnregisterWindow(WindowContext ctx)
    {
        if (ctx == null) return;
        // Detach window-scoped extensions before removing the context
        // so OnDetachedFromWindow can still observe its host.
        ExtensionManager.Instance.OnWindowUnregistered(ctx);
        mWindows.Remove(ctx);
        if (ReferenceEquals(mCurrentlyActiveWindowContext, ctx))
            CurrentlyActiveWindowContext = mWindows.Count > 0 ? mWindows[0] : null;
    }

    // ---- IApplicationContext --------------------------------------
    IReadOnlyList<PackageInstance> IApplicationContext.PackageInstances => mPackageInstances;
    IReadOnlyList<WindowContext> IApplicationContext.Windows => mWindows;

    private PackageInstance mActivePackageInstance;

    /// <summary>
    /// Phase 6: the currently-active <see cref="PackageInstance"/> —
    /// owns the definitional state and the live primary
    /// <see cref="TrackerState"/> instances. Constructed when a pack
    /// activates (post-load); replaced when a different pack activates;
    /// null before any pack has been loaded.
    ///
    /// <para>
    /// Lifetime is owned by ApplicationModel, NOT by PackageManager
    /// (per plan §6.1) — PackageManager handles pack discovery /
    /// install / resolution; PackageInstance tracks the active
    /// session of a pack. They communicate only via events.
    /// </para>
    /// </summary>
    public PackageInstance ActivePackageInstance
    {
        get { return mActivePackageInstance; }
        private set
        {
            SetProperty(ref mActivePackageInstance, value);
            NotifyPropertyChanged(nameof(PrimaryState));
        }
    }

    /// <summary>
    /// Phase 6: the active primary <see cref="TrackerState"/> the UI
    /// is bound to. Null before any pack is loaded; otherwise the
    /// first state in <see cref="ActivePackageInstance"/>.States.
    /// (Phase 6 step 7 establishes one primary; multi-primary support
    /// is a later enhancement.)
    ///
    /// <para>
    /// Today, <c>PrimaryState.Items</c> / <c>PrimaryState.Locations</c>
    /// / etc. are the same instances as <c>ApplicationModel.Instance?.PrimaryState?.Items</c> /
    /// <c>ApplicationModel.Instance?.PrimaryState?.Locations</c> / etc. (the primary state
    /// "adopts" the singletons populated by pack-load).
    /// </para>
    /// </summary>
    public TrackerState PrimaryState
    {
        get
        {
            // Phase 7 polish: prefer the currently-active window's
            // ActiveState so consumers (AcquireLayouts, MCP tools,
            // the script bridge) automatically pick up the user's
            // tab selection. Fall back to the first state in the
            // active PackageInstance if no window is bound yet
            // (e.g. during initial pack-load before any UI is up).
            var ctxState = mCurrentlyActiveWindowContext?.ActiveState;
            if (ctxState != null)
                return ctxState;
            var pi = mActivePackageInstance;
            if (pi == null) return null;
            foreach (var kvp in pi.States)
                return kvp.Value;
            return null;
        }
    }

    public string MainWindowTitle
    {
        get
        {
            string title = string.Format("EmoTracker {0}", ApplicationVersion.Current);

            if (ActiveGamePackage != null && ActiveGamePackageVariant != null)
            {
                title = string.Format("{0}  ::  {1} | {2}", title, ActiveGamePackage.DisplayName, ActiveGamePackageVariant.DisplayName);
            }
            else if (ActiveGamePackage != null)
            {
                title = string.Format("{0}  ::  {1}", title, ActiveGamePackage.DisplayName);

            }

            return title;
        }
    }

    public Layout BroadcastLayout
    {
        get { return field; }
        protected set { SetProperty(ref field, value); }
    }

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

        //  Force initialize core managers
        PackageManager.CreateInstance();
        PackageManager.Instance.Initialize();

        InitializePackageManagerViews();

        // Phase 7.1.h: no preallocated PrimaryState. The first
        // ApplicationModel.ActivatePackage call constructs the initial
        // PackageInstance against the (pack, variant) being activated
        // and promotes its DefinitionalState to the primary state.

        // Install the cross-assembly resolver hooks so EmoTracker.Data
        // and EmoTracker.UI code can reach the currently-active primary
        // state without consulting an ambient slot. Each resolver
        // evaluates the relevant state on call rather than caching one.
        ActiveSession.PrimaryStateResolver = () => PrimaryState;
        ActiveSession.PackageInstanceForPackageResolver = pkg =>
            mPackageInstances.FirstOrDefault(p => ReferenceEquals(p.GamePackage, pkg));
        ApplicationSettings.ActiveSessionSettingsResolver = () => PrimaryState?.Settings;
        LayoutReferenceConverter.ActiveLayoutsResolver = () => PrimaryState?.Layouts;

        // Notification service install — now that the primary state's
        // ScriptManager exists, give it the back-reference for
        // pack-script-driven notifications.
        PrimaryState?.Scripts?.SetNotificationService(this);

        // Subscribe to PackageLoader's static events so the app-wide
        // side effects (image cache clear, layout refresh, extension
        // notifications) fire on every pack-load against any state.
        PackageLoader.OnPackageLoadStarting += OnPackageLoadStartingHandler;
        PackageLoader.OnPackageLoadComplete += OnPackageLoadCompleteHandler;

        RefreshCommand = new AsyncDelegateCommand(RefreshHandler);
        ResetUserDataCommand = new DelegateCommand(ResetUserDataHandler);
        OpenPackOverrideFolderCommand = new DelegateCommand(OpenPackOverrideFolderHandler);
        ActivatePackCommand = new DelegateCommand(ActivatePackHandler);
        ShowPackageManagerCommand = new DelegateCommand(ShowPackManagerHandler);
        ExportPackageOverrideCommand = new DelegateCommand(ExportPackageOverrideHandler);
        SaveCommand = new AsyncDelegateCommand(SaveHandler, CanSave);
        SaveAsCommand = new AsyncDelegateCommand(SaveAsHandler, CanSave);
        OpenCommand = new AsyncDelegateCommand(OpenHandler);
        SaveAllCommand = new AsyncDelegateCommand(SaveAllHandler, CanSaveAll);

        OpenPackageDocumentationCommand = new DelegateCommand(OpenPackageDocumentation, CanOpenPackageDocumentation);
        ResetLayoutScaleCommand = new DelegateCommand(ResetLayoutScale);

        ShowBroadcastViewCommand = new DelegateCommand(ShowBroadcastView);
        ShowDeveloperTerminalCommand = new DelegateCommand(ShowDeveloperTerminal);

        InstallPackageCommand = new DelegateCommand(InstallPackage);
        UninstallPackageCommand = new DelegateCommand(UninstallPackage, CanUninstallPackage);

        // When HTTP game images finish downloading, refresh the package list once.
        // Multiple images often load near-simultaneously, so we coalesce the refreshes:
        // the first completion schedules a single Background-priority update; subsequent
        // completions that arrive before it runs are folded into that one refresh.
        IconUtility.HttpImageLoaded += OnHttpImageLoaded;
    }

    bool _httpRefreshScheduled = false;

    void OnHttpImageLoaded(object? sender, EventArgs e)
    {
        // Coalesce multiple near-simultaneous completions into one Background-priority refresh.
        if (_httpRefreshScheduled) return;
        _httpRefreshScheduled = true;
        Dispatcher.UIThread.Post(() =>
        {
            _httpRefreshScheduled = false;

            // Resolve game banner images into ResolvedImage so that
            // bindings ({Binding Game.Image.ResolvedImage}) update.
            // HTTP images bypass the ImageReferenceService pipeline
            // (they download asynchronously into IconUtility.sHttpCache),
            // so we bridge the two systems here.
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
        // Phase 7.6: Initialize is idempotent — additional MainWindow
        // instances (spawned by tear-off in Phase 7.9) call Initialize
        // in their ctor; we run the heavy setup once.
        if (mInitialized) return;
        mInitialized = true;

        //  Start the image resolution service.  When --no-async-images is
        //  set, resolution falls back to synchronous on-demand behaviour.
        ImageReferenceService.Instance.SyncMode = ApplicationSettings.Instance.NoAsyncImages;
        ImageReferenceService.Instance.Start();

        //  The providers live in this project; EmoTracker.Data holds the
        //  registry but cannot reference them.
        EmoTracker.Data.AutoTracking.AutoTrackingProviderRegistry.Instance
            .Register(() => new Providers.NWA.NwaProvider());
        EmoTracker.Data.AutoTracking.AutoTrackingProviderRegistry.Instance
            .Register(() => new Providers.SNI.SniProvider());

        //  Load and start extensions. Install the ExtensionManager
        //  as the lifecycle observer FIRST so package- and tracker-
        //  scoped extensions are attached as PackageInstances /
        //  TrackerStates are created during pack load.
        StateLifecycle.Observer = ExtensionManager.Instance;
        ExtensionManager.CreateInstance();

        LuaDebugger = new Extensions.LuaDebugger.LuaDebuggerExtension();
        TwitchChat = new Extensions.Twitch.TwitchExtension();
        VoiceControl = new Extensions.VoiceRecognition.VoiceRecognitionExtension();
        StartApplicationServices();

        //Open up the last active package if set and installed
        bool success;
        string msg;

        (success, msg) = LoadDefaultPackage();

        if (!string.IsNullOrWhiteSpace(msg))
        {
            PushMarkdownNotification(NotificationType.Error, msg);
        }

        // Phase 6 step 7's RebindActivePackageInstanceFromSingletons
        // fires from Tracker_OnPackageLoadComplete (which runs as a
        // side effect of LoadDefaultPackage above). No explicit call
        // needed here.

        NotifyPropertyChanged("MainWindowTitle");
    }

    public TrackerState LoadNewPack(IGamePackage package, IGamePackageVariant variant)
    {
        if (package == null) throw new ArgumentNullException(nameof(package));

        var pi = GetOrCreatePackageInstance(package, variant);
        string name = package.UniqueID + " #" + (pi.States.Count + 1);
        return pi.PromoteDefinitionalAsPrimary(name);
    }

    void ClosePackageInstance(PackageInstance pi)
    {
        mPackageInstances.Remove(pi);
        if (ReferenceEquals(pi, mActivePackageInstance))
        {
            ActivePackageInstance = mPackageInstances.Count > 0 ? mPackageInstances[0] : null;
        }
        pi.Dispose();
    }

    /// <summary>
    /// Remove a state from its <see cref="PackageInstance"/> and, if
    /// that was the PI's last state, also release the PI itself
    /// (drop from <see cref="PackageInstances"/> + dispose). Use
    /// this rather than calling <c>pi.RemoveState</c> directly on
    /// any code path that's user-driven (close-tab, activate-into-
    /// existing-tab, workspace-restore swap-out) so the app
    /// doesn't accumulate empty PIs after every interaction.
    ///
    /// <para>
    /// Returns true iff a state was actually removed.
    /// </para>
    /// </summary>
    public bool RemoveStateFromPackage(TrackerState state)
    {
        if (state == null) return false;
        var pi = state.PackageInstance;
        if (pi == null)
        {
            state.Dispose();
            return true;
        }

        bool removed = pi.RemoveState(state.Id);
        // If this was the last state on the PI, the PI no longer
        // has any user-facing tabs and there's no reason to keep
        // its catalogs / Lua interpreters / image caches around.
        // ClosePackageInstance handles the active-instance pointer
        // shuffle if `pi` happens to be the currently-active one.
        if (removed && pi.States.Count == 0)
        {
            ClosePackageInstance(pi);
        }
        return removed;
    }

    /// <summary>
    /// Notifies UI bindings that pack metadata on the active state may
    /// have changed. Pack identity now lives on the state's
    /// <see cref="TrackerState.PackageInstance"/> back-reference; this
    /// method just fans out a <c>NotifyPropertyChanged(PrimaryState)</c>
    /// for any binding that reads through the active-pack getters.
    /// </summary>
    void OnActivePackageMetadataChanged()
    {
        NotifyPropertyChanged(nameof(PrimaryState));
    }

    // ShowBroadcastView routes to the currently-active MainWindow,
    // each of which owns its own per-window BroadcastView (see
    // MainWindow.ShowBroadcastView). This is the F2 / menu entry
    // point: the user gets a broadcast feed for the window they're
    // currently looking at, following its active tab.
    private void ShowBroadcastView(object obj)
    {
        var ctx = mCurrentlyActiveWindowContext ?? mWindows.FirstOrDefault();
        if (ctx?.OwnerWindow is MainWindow mw)
            mw.ShowBroadcastView();
    }

    // Surfaces "the broadcast view to use" for callsites that don't
    // know which window to ask (e.g., the screenshot tools). Returns
    // the active window's broadcast view if open, null otherwise.
    public BroadcastView BroadcastView
    {
        get
        {
            var ctx = mCurrentlyActiveWindowContext ?? mWindows.FirstOrDefault();
            return (ctx?.OwnerWindow as MainWindow)?.BroadcastView;
        }
    }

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

        package.Install();
    }

    private async void UninstallPackage(object obj)
    {
        var package = (PackageRepositoryEntry)obj;

        string msg = $"You are about to uninstall \"{package.Name}\". This will remove all the files associated with the package as well as the overrides. Do you wish to continue?";
        string caption = "Uninstall Package";
        bool res = await DialogService.Instance.ShowYesNoAsync(caption, msg);

        if (!res) { return; }

        UninstallResult ures = package.Uninstall();
        switch (ures)
        {
            case UninstallResult.Success:
                break;
            case UninstallResult.FailedUninstall:
                msg = $"Failed to uninstall \"{package.Name}\"! Please ensure no other applications are using the file and try again.";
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
        if (package != null && package.ExistingPackage != null && package.ExistingPackage.Source != null && package.ExistingPackage.Source as ZipPackageSource != null)
            return true;

        return false;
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
Failed to find or create the active pack's override folder at `{0}`.

Make sure you have available disk space and permissions for the selected location.",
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
                GamePackage package = ActiveGamePackage as GamePackage;
                if (package != null)
                {
                    package.ExportUserOverride(filename);
                }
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

            Reload();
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
            Reload();
        }

        WindowService.Instance.FocusMainWindow();
    }

    private void ActivatePackHandler(object obj)
    {
        Dispatch.BeginInvoke(() =>
        {
            IGamePackage package = obj as IGamePackage;
            IGamePackageVariant variant = obj as IGamePackageVariant;

            if (variant != null)
            {
                ActivatePackage(variant.Package, variant);
            }
            else if (package != null)
            {
                ActivatePackage(package, null);
            }
        });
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

        string filename = await DialogService.Instance.OpenFileAsync("EmoTracker Save File (*.json)|*.json", defaultSaveDataPath);
        if (filename != null)
        {
            // Sniff the JSON envelope: a multi-window workspace file
            // declares `type = "emotracker_workspace"`. Anything else
            // (including legacy save files which don't have a `type`
            // key at all) is treated as a single-pack save and loaded
            // into the current tab.
            bool isWorkspace = TrySniffWorkspaceFile(filename);
            if (isWorkspace)
            {
                try
                {
                    JObject root;
                    using (var reader = new StreamReader(filename))
                        root = (JObject)JToken.ReadFrom(new JsonTextReader(reader));

                    RestoreWorkspaceFromJObject(root);

                    PushMarkdownNotification(NotificationType.Message, string.Format(
                        @"### Workspace Loaded
Successfully restored workspace from ```{0}```",
                        filename));
                }
                catch (Exception ex)
                {
                    await DialogService.Instance.ShowOKAsync("Failed to load workspace…",
                        "Failed to load the requested workspace save file.\n\n" + ex.Message);
                }
            }
            else if (!LoadProgress(filename))
            {
                Reload();

                await DialogService.Instance.ShowOKAsync("Failed to load save data...",
                    "Failed to load the requested save file. Possible reasons include:\n\n" +
                    "• The original pack or variant no longer exists\n" +
                    "• The save data has been corruped\n" +
                    "• The pack version is different from the version used to save\n" +
                    "• The pack contents do not match the save data.\n\n" +
                    "Note that certain types of user overrides can affect this, if added/changed since saving.");
            }
            else
            {
                mCurrentSavePath = filename;
            }
        }

        tcs?.TrySetResult(null);
    }

    // Quick sniff: read just enough of the JSON to determine whether
    // the file is a workspace envelope. Returns false on any IO /
    // parse error; the caller falls through to the single-pack path
    // and surfaces an error there if the file is genuinely broken.
    static bool TrySniffWorkspaceFile(string path)
    {
        try
        {
            using (var reader = new StreamReader(path))
            using (var jr = new JsonTextReader(reader))
            {
                while (jr.Read())
                {
                    if (jr.TokenType == JsonToken.PropertyName && (string)jr.Value == "type")
                    {
                        if (jr.Read() && jr.TokenType == JsonToken.String)
                            return (string)jr.Value == WorkspaceTypeMarker;
                        return false;
                    }
                    // Don't recurse into nested objects/arrays — the
                    // workspace marker is at the top level. Skip past
                    // any nested values we encounter on the way to the
                    // next top-level property.
                    if (jr.TokenType == JsonToken.StartObject && jr.Depth > 1) jr.Skip();
                    else if (jr.TokenType == JsonToken.StartArray && jr.Depth > 0) jr.Skip();
                }
            }
        }
        catch
        { /* not parseable as JSON, or IO error — caller handles */
        }
        return false;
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

        //  Ensure the default save directory exists
        try
        {
            if (!Directory.Exists(defaultSaveDataPath))
                Directory.CreateDirectory(defaultSaveDataPath);
        }
        catch
        {
            PushMarkdownNotification(NotificationType.Error, string.Format(
                @"### Failed to Save Progress
Failed to create the default save directory at ```{0}```. Make sure you have available disk space and permissions for the default location.",
                defaultSaveDataPath)
            );
        }

        string filename = await DialogService.Instance.SaveFileAsync("EmoTracker Save File (*.json)|*.json", defaultSaveDataPath);
        if (filename != null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(filename));
            SaveProgress(filename);
        }

        tcs?.TrySetResult(null);
    }

    // Phase 7.10: exposed to BundleService for per-state save round-trips.
    // (Pre-Phase-7 was private; visibility widened, signature unchanged.)
    /// <summary>
    /// Application-lifetime services. Constructed and started here rather
    /// than discovered, so startup reads as a list of what the app does.
    /// </summary>
    public Extensions.LuaDebugger.LuaDebuggerExtension LuaDebugger { get; private set; }
    public Extensions.Twitch.TwitchExtension TwitchChat { get; private set; }
    public Extensions.VoiceRecognition.VoiceRecognitionExtension VoiceControl { get; private set; }

    void StartApplicationServices()
    {
        // A service that fails to start must not strand the ones after it.
        try { VoiceControl.Start(this); } catch (Exception e) { Log.Warn("Voice control failed to start: {0}", e); }
        try { LuaDebugger.Start(this); } catch (Exception e) { Log.Warn("Lua debugger failed to start: {0}", e); }
        try { TwitchChat.Start(this); } catch (Exception e) { Log.Warn("Twitch chat failed to start: {0}", e); }
    }

    public void StopApplicationServices()
    {
        try { TwitchChat?.Stop(); } catch (Exception e) { Log.Warn("Twitch chat failed to stop: {0}", e); }
        try { LuaDebugger?.Stop(); } catch (Exception e) { Log.Warn("Lua debugger failed to stop: {0}", e); }
        try { VoiceControl?.Stop(); } catch (Exception e) { Log.Warn("Voice control failed to stop: {0}", e); }
    }

    public bool SaveProgress(string path)
    {
        if (!CanSave(null))
            return false;

        var target = PrimaryState;
        if (target == null) return false;

        try
        {
            bool bResult = target.SaveProgress(path, (JObject root) =>
            {
                root["main_window_width"] = WindowService.Instance.MainWindowWidth;
                root["main_window_height"] = WindowService.Instance.MainWindowHeight;


                // Tracker-scoped state belongs to the state being saved.
                // Written unconditionally so a save with no notes still
                // clears whatever the loading session had.
                JObject trackerExtensionData = new JObject();
                foreach (var extension in ExtensionManager.Instance.GetTrackerExtensions(target))
                {
                    JToken data = extension.SerializeToJson();
                    if (data != null)
                        trackerExtensionData[extension.UID] = data;
                }

                root["tracker_extensions"] = trackerExtensionData;
            });

            if (bResult)
            {
                mCurrentSavePath = path;
                // Phase 7.11 polish: clear the modified marker on the
                // active state once the save succeeds.
                PrimaryState?.MarkClean();

                PushMarkdownNotification(NotificationType.Message, string.Format(
                    @"### Progress Saved
Successfully saved progress to ```{0}```",
                    path)
                );

                return true;
            }
        }
        catch
        {
        }


        PushMarkdownNotification(NotificationType.Error, string.Format(
            @"### Failed to Save Progress
Failed to save progress to ```{0}```. Make sure you have available disk space and permissions for the selected location.",
            path));

        return false;
    }

    // ----- Workspace (multi-state, multi-window) save/load -----------

    // Workspace JSON envelope identifier — versioned so future format
    // changes can be detected and migrated. Bumped only when the
    // envelope shape itself changes incompatibly.
    const string WorkspaceTypeMarker = "emotracker_workspace";
    const int WorkspaceFormatVersion = 1;

    bool CanSaveAll(object obj)
    {
        return mWindows.Any(ctx => ctx.ActiveState?.PackageInstance?.GamePackage != null);
    }

    async void SaveAllHandler(object obj, TaskCompletionSource<object> tcs)
    {
        string defaultSaveDataPath = Path.Combine(UserDirectory.Path, "saves");
        try
        {
            if (!Directory.Exists(defaultSaveDataPath))
                Directory.CreateDirectory(defaultSaveDataPath);
        }
        catch
        { /* defensive */
        }

        string filename = await DialogService.Instance.SaveFileAsync(
            "EmoTracker Workspace (*.json)|*.json", defaultSaveDataPath);
        if (string.IsNullOrWhiteSpace(filename))
        {
            tcs?.TrySetResult(null);
            return;
        }

        try
        {
            JObject root = BuildWorkspaceJObject();
            using (TextWriter textWriter = new StreamWriter(filename))
            using (JsonTextWriter writer = new JsonTextWriter(textWriter))
            {
                writer.Formatting = Formatting.Indented;
                root.WriteTo(writer);
            }

            mWindows.FirstOrDefault()?.ActiveState?.MarkClean();

            PushMarkdownNotification(NotificationType.Message, string.Format(
                @"### Workspace Saved
Successfully saved to ```{0}```",
                filename));
        }
        catch (Exception ex)
        {
            PushMarkdownNotification(NotificationType.Error, string.Format(
                @"### Failed to Save Workspace
Failed to save workspace to ```{0}```.

{1}",
                filename, ex.Message));
        }

        tcs?.TrySetResult(null);
    }

    JObject BuildWorkspaceJObject()
    {
        var root = new JObject();
        root["type"] = WorkspaceTypeMarker;
        root["version"] = WorkspaceFormatVersion;
        root["creation_time"] = DateTime.Now.ToString();

        var ctx = mWindows.FirstOrDefault();
        if (ctx?.OwnerWindow is Window w)
        {
            try
            {
                root["x"] = w.Position.X;
                root["y"] = w.Position.Y;
                root["width"] = double.IsFinite(w.Width) ? w.Width : 0.0;
                root["height"] = double.IsFinite(w.Height) ? w.Height : 0.0;
                root["maximized"] = w.WindowState == WindowState.Maximized;
            }
            catch { /* defensive */ }
        }

        var state = ctx?.ActiveState;
        var stateData = state?.SaveProgressToJObject();
        if (stateData != null)
        {
            root["state_name"] = state.Name ?? string.Empty;
            root["state"] = stateData;
        }

        return root;
    }

    void RestoreWorkspaceFromJObject(JObject root)
    {
        // 1. Clear current state and dispose all PackageInstances.
        var ctx = mWindows.FirstOrDefault();
        if (ctx != null)
            ctx.ActiveState = null;
        foreach (var pi in new List<PackageInstance>(mPackageInstances))
        {
            try { pi.Dispose(); }
            catch { /* defensive */ }
        }
        mPackageInstances.Clear();

        if (ctx == null) return;
        var targetWindow = ctx.OwnerWindow as MainWindow;
        if (targetWindow == null) return;

        // 2. Restore window geometry.
        try
        {
            bool maximized = root.GetValue<bool>("maximized", false);
            int x = (int)root.GetValue<double>("x", targetWindow.Position.X);
            int y = (int)root.GetValue<double>("y", targetWindow.Position.Y);
            double width = root.GetValue<double>("width", 0.0);
            double height = root.GetValue<double>("height", 0.0);

            if (!maximized)
            {
                targetWindow.WindowStartupLocation = WindowStartupLocation.Manual;
                targetWindow.Position = new PixelPoint(x, y);
                if (width > 0) targetWindow.Width = width;
                if (height > 0) targetWindow.Height = height;
            }
            else
            {
                targetWindow.WindowState = WindowState.Maximized;
            }
        }
        catch { /* defensive */ }

        // 3. Restore state.
        var stateData = root.GetValue<JObject>("state");
        if (stateData != null)
        {
            var state = RestoreStateFromJObject(root.GetValue<string>("state_name"), stateData);
            if (state != null)
            {
                ctx.ActiveState = state;
                state.MarkClean();
            }
        }

        // 4. Refresh app-wide state.
        ActivePackageInstance = ctx.ActiveState?.PackageInstance;
        NotifyPropertyChanged(nameof(PrimaryState));
        FirePackageLoadedFanout();
    }

    TrackerState RestoreStateFromJObject(string stateName, JObject stateData)
    {
        string packageUID = stateData.GetValue<string>("package_uid");
        string packageVariantUID = stateData.GetValue<string>("package_variant_uid");
        if (string.IsNullOrWhiteSpace(packageUID)) return null;

        IGamePackage package = PackageManager.Instance.FindInstalledPackage(packageUID);
        if (package == null) return null;
        IGamePackageVariant variant = !string.IsNullOrWhiteSpace(packageVariantUID)
            ? package.FindVariant(packageVariantUID)
            : package.AvailableVariants?.FirstOrDefault();

        var pi = GetOrCreatePackageInstance(package, variant);
        string name = !string.IsNullOrWhiteSpace(stateName) ? stateName : package.UniqueID;
        var primary = pi.PromoteDefinitionalAsPrimary(name);

        if (!primary.LoadProgressFromJObject(stateData))
        {
            try { RemoveStateFromPackage(primary); }
            catch { /* defensive */ }
            return null;
        }

        return primary;
    }

    public bool LoadProgress(string path)
    {
        var target = PrimaryState;
        if (target == null) return false;

        // Snapshot the PI before the load. TrackerState.LoadProgress creates
        // a brand-new PackageInstance for the save's (pack, variant), leaving
        // the old one stranded in mPackageInstances and never disposed.
        var oldPi = target.PackageInstance;

        if (target.LoadProgress(path, (JObject root) =>
            {
                WindowService.Instance.MainWindowWidth = root.GetValue<double>("main_window_width", WindowService.Instance.MainWindowWidth);
                WindowService.Instance.MainWindowHeight = root.GetValue<double>("main_window_height", WindowService.Instance.MainWindowHeight);

                // Driven by the live extension list, not the saved keys: an
                // extension missing from the file must be reset, not left
                // holding the previous session's state.
                JObject trackerExtensionData = root.GetValue<JObject>("tracker_extensions");
                foreach (var ext in ExtensionManager.Instance.GetTrackerExtensions(target))
                    ext.DeserializeFromJson(trackerExtensionData?[ext.UID]);
            }))
        {
            // If LoadProgress swapped to a new PI, transfer the state so
            // the old PI can be cleanly disposed (freeing its image caches,
            // definitional state, and Lua interpreter — ~600 MB for large packs).
            var newPi = target.PackageInstance;
            if (!ReferenceEquals(oldPi, newPi))
            {
                oldPi?.MigrateStateTo(target, newPi);
                mPackageInstances.Add(newPi);
                if (ReferenceEquals(mActivePackageInstance, oldPi))
                    ActivePackageInstance = newPi;
                mPackageInstances.Remove(oldPi);
                if (oldPi != null && oldPi.States.Count == 0)
                    oldPi.Dispose();
            }

            AcquireLayouts();
            // Phase 7.11 polish: a freshly-loaded state isn't dirty
            // — clear the modified marker for the active state.
            PrimaryState?.MarkClean();
            return true;
        }

        return false;
    }

        #endregion

        #region -- Assistance --

    private bool CanOpenPackageDocumentation(object obj = null)
    {
        if (ActiveGamePackage != null)
        {
            PackageRepositoryEntry entry = PackageManager.Instance.FindRepositoryEntry(ActiveGamePackage.UniqueID);
            if (entry != null && !string.IsNullOrWhiteSpace(entry.DocumentationURL))
                return true;
        }

        return false;
    }

    private void OpenPackageDocumentation(object obj = null)
    {
        if (ActiveGamePackage != null)
        {
            PackageRepositoryEntry entry = PackageManager.Instance.FindRepositoryEntry(ActiveGamePackage.UniqueID);
            if (entry != null && !string.IsNullOrWhiteSpace(entry.DocumentationURL))
                WindowService.Instance.OpenUrl(entry.DocumentationURL);
        }
    }

        #endregion

#region -- ICodeProvider --

    private void GetFilteredCodeAndProvider(ref string code, out ICodeProvider provider)
    {
        // Phase 6 step 11: route through PrimaryState for the per-state
        // code lookup. Falls back to singletons for the pre-pack-load
        // window where PrimaryState is null.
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

    public void Reload()
    {
        ExpireAllNotifications();
        PrimaryState?.Reload();
    }

    // ---- Phase 7.1.g: app-wide pack-load orchestration ----------------
    // Tracker singleton is gone; ApplicationModel is the entry point for
    // pack activation against the primary state.

    /// <summary>
    /// Activates <paramref name="package"/> (with optional
    /// <paramref name="variant"/>): finds an existing
    /// <see cref="PackageInstance"/> for the (pack, variant) pair or
    /// constructs a fresh one (running <see cref="PackageLoader.LoadInto"/>
    /// against its <see cref="PackageInstance.DefinitionalState"/>),
    /// then promotes the definitional state to the primary
    /// <see cref="TrackerState"/> and adds it to the active window.
    /// </summary>
    public void ActivatePackage(IGamePackage package, IGamePackageVariant variant = null)
    {
        if (package == null) return;

        // Validate variant; fall back to first available.
        if (variant != null && package.AvailableVariants != null
            && !package.AvailableVariants.Contains(variant))
        {
            variant = null;
        }
        if (variant == null && package.AvailableVariants != null)
            variant = package.AvailableVariants.FirstOrDefault();

        var pi = GetOrCreatePackageInstance(package, variant);

        ApplicationSettings.Instance.LastActivePackage = package.UniqueID;
        ApplicationSettings.Instance.LastActivePackageVariant = variant?.UniqueID;
        PackageManager.Instance.RefreshActiveState();

        string stateName = package.UniqueID + " #" + (pi.States.Count + 1);
        var primary = pi.PromoteDefinitionalAsPrimary(stateName);

        ActivePackageInstance = pi;

        var ctx = mCurrentlyActiveWindowContext ?? mWindows.FirstOrDefault();
        if (ctx != null)
        {
            var oldState = ctx.ActiveState;
            ctx.ActiveState = primary;
            if (oldState != null)
            {
                if (oldState.PackageInstance != null)
                    RemoveStateFromPackage(oldState);
                else
                    oldState.Dispose();
            }
        }

        NotifyPropertyChanged(nameof(PrimaryState));

        // Now that PrimaryState is non-null, run the deferred app-level
        // package-loaded side effects (extensions, layouts, etc.).
        // Pass the freshly-promoted primary so its dirty flag is the
        // only one that gets cleared.
        FirePackageLoadedFanout(primary);
    }

    /// <summary>
    /// Finds the existing <see cref="PackageInstance"/> matching
    /// <paramref name="package"/> / <paramref name="variant"/>, or
    /// constructs a new one and runs <see cref="PackageLoader.LoadInto"/>
    /// against its <see cref="PackageInstance.DefinitionalState"/>.
    /// </summary>
    public PackageInstance GetOrCreatePackageInstance(IGamePackage package, IGamePackageVariant variant)
    {
        if (package == null) throw new ArgumentNullException(nameof(package));

        var existing = mPackageInstances.FirstOrDefault(p =>
            ReferenceEquals(p.GamePackage, package)
            && ReferenceEquals(p.ActiveVariant, variant));
        if (existing != null) return existing;

        var pi = new PackageInstance(package, variant);

        // Phase 7.1.h: register the PI BEFORE the load so the
        // PackageInstanceForPackageResolver can find it during pack
        // parse — ImageReference factory methods stamp the PI back-ref
        // by walking this collection.
        mPackageInstances.Add(pi);

        // Load the pack into the PI's DefinitionalState. This is the
        // single canonical pack-load per (pack, variant) pair —
        // subsequent activations promote from here rather than re-loading.
        PackageLoader.LoadInto(pi.DefinitionalState, package, variant);

        return pi;
    }

    /// <summary>True iff the primary state's active pack has the given UID.</summary>
    public bool IsActivePackage(string uniqueId) => PrimaryState?.IsActivePackage(uniqueId) ?? false;

    /// <summary>The active pack on the primary state.</summary>
    public IGamePackage ActiveGamePackage => PrimaryState?.PackageInstance?.GamePackage;

    /// <summary>The active variant on the primary state.</summary>
    public IGamePackageVariant ActiveGamePackageVariant => PrimaryState?.PackageInstance?.ActiveVariant;

    /// <summary>The pack's <c>DisabledImageFilterSpec</c> on the primary state.</summary>
    public string DisabledImageFilterSpec => PrimaryState?.DisabledImageFilterSpec ?? "grayscale, dim";

    /// <summary>The pack's <c>AllowResize</c> on the primary state.</summary>
    public bool AllowResize => PrimaryState?.AllowResize ?? true;

    /// <summary>
    /// App-wide event fired before any pack-load (against any state).
    /// Subscribers do NOT need to filter by target state — the legacy
    /// behaviour was app-wide.
    /// </summary>
    public event EventHandler PackageLoadStarting;

    /// <summary>
    /// App-wide event fired after any pack-load (against any state)
    /// completes.
    /// </summary>
    public event EventHandler PackageLoadComplete;

    /// <summary>
    /// Loads the user's last-used pack (or command-line override),
    /// falling back to defaults when the requested variant doesn't
    /// exist. Returns success + an optional warning message about
    /// fallback behaviour.
    /// </summary>
    public (bool, string) LoadDefaultPackage()
    {
        string loadpack = string.IsNullOrEmpty(ApplicationSettings.Instance.CommandLinePackage)
            ? ApplicationSettings.Instance.LastActivePackage
            : ApplicationSettings.Instance.CommandLinePackage;
        string loadvar = string.IsNullOrEmpty(ApplicationSettings.Instance.CommandLinePackageVariant)
            ? ApplicationSettings.Instance.LastActivePackageVariant
            : ApplicationSettings.Instance.CommandLinePackageVariant;

        var package = PackageManager.Instance.FindInstalledPackage(loadpack);
        if (package == null)
            return (true, string.Empty);

        IGamePackageVariant variant = null;
        bool found = false;
        if (package.AvailableVariants != null)
        {
            if (!string.IsNullOrWhiteSpace(loadvar))
            {
                foreach (var v in package.AvailableVariants)
                {
                    if (string.Equals(v.UniqueID, loadvar, StringComparison.Ordinal))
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

        ActivatePackage(package, variant);

        if (!found && !string.IsNullOrWhiteSpace(loadvar))
        {
            if (variant != null)
                return (false, $"### Package Variant {loadvar} not found, loading default variant `{variant.UniqueID}` for {loadpack}");
            return (false, $"### Package Variant {loadvar} not found, loading default pack for {loadpack}");
        }
        return (true, string.Empty);
    }

    private void OnPackageLoadStartingHandler(object sender, PackageLoader.PackageLoadEventArgs e)
    {
        //  Reset the current save path
        mCurrentSavePath = null;

        NotifyPropertyChanged("MainWindowTitle");
        // Phase 7.1.h: image caches are owned by PackageInstance now;
        // a pack-load starting on one PI doesn't disturb others, and
        // each PI's cache is freed by its Dispose. The service-level
        // ClearImageCache is no longer called here — only when an
        // entire PI tears down.
        mPreviousNotifications.Clear();

        OpenPackageDocumentationCommand.RaiseCanExecuteChanged();

        PackageLoadStarting?.Invoke(this, EventArgs.Empty);
    }
    private void OnPackageLoadCompleteHandler(object sender, PackageLoader.PackageLoadEventArgs e)
    {
        // Phase 7.1.h: when the load target is a PackageInstance's
        // DefinitionalState, no primary state exists yet — the caller
        // (ApplicationModel.ActivatePackage) is responsible for promoting
        // it to a primary state and then driving FirePackageLoadedFanout.
        // Skip the app-level fan-out here in that case so extensions
        // (VoiceRecognition / AutoTracker / NoteTaking) and AcquireLayouts
        // don't see a null PrimaryState.
        var target = e.Target;
        if (target != null && ReferenceEquals(target, target.PackageInstance?.DefinitionalState))
            return;

        FirePackageLoadedFanout(target);
    }

    /// <summary>
    /// Phase 7.1.h: app-level package-loaded side effects — extension
    /// notification, layout acquisition, dirty-marker reset, focus
    /// restore, app-level <see cref="PackageLoadComplete"/> event.
    /// Invoked by <see cref="OnPackageLoadCompleteHandler"/> for
    /// primary-state loads (Reload / LoadProgress) and explicitly by
    /// <see cref="ActivatePackage"/> after the definitional-state load
    /// + promotion has produced the new primary.
    ///
    /// <para>
    /// <paramref name="loadedState"/> is the state whose pack was just
    /// loaded (or null when the fan-out fires for a workspace
    /// restore covering many states; in that case the workspace
    /// restore path has already cleared the dirty flag on the
    /// states it touched). Only this state's dirty marker is
    /// cleared; other tabs' modified flags are left intact, so
    /// loading the same pack into a fresh tab doesn't surprise the
    /// user by clearing modifications on existing tabs.
    /// </para>
    /// </summary>
    void FirePackageLoadedFanout(TrackerState loadedState = null)
    {
        // App-level OnPackageLoaded fan-out is no longer needed — the
        // four-scope ExtensionManager already attached per-package and
        // per-state extensions when the PackageInstance / TrackerState
        // were created. Extensions that need to react to the load
        // event itself subscribe to PackageLoader.OnPackageLoadComplete
        // directly (see VoiceRecognitionExtension.Start, AutoTrackerExtension).
        AcquireLayouts();

        OnActivePackageMetadataChanged();

        // A freshly-loaded pack isn't dirty — but only clear the
        // marker on the specific state that was loaded. Loading the
        // same pack into a new tab must NOT clobber sibling tabs'
        // dirty flags (their state hasn't changed; only this tab's
        // catalogs were just rebuilt).
        loadedState?.MarkClean();

        OpenPackageDocumentationCommand.RaiseCanExecuteChanged();

        WindowService.Instance.FocusMainWindow();

        PackageLoadComplete?.Invoke(this, EventArgs.Empty);
    }
    public void AcquireLayouts()
    {
        // Phase 6 step 11: layouts come through the primary state, with
        // a singleton fallback for the pre-pack-load AcquireLayouts
        // path.
        LayoutManager layouts = PrimaryState?.Layouts;
#pragma warning disable CS0618 // legacy fallback if AcquireLayouts is called pre-RebindActivePackageInstanceFromSingletons
        layouts ??= Instance?.PrimaryState?.Layouts;
#pragma warning restore CS0618
        try
        {
            BroadcastLayout = layouts?.FindLayout("tracker_broadcast");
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
            //Added checking for ActiveGamePacakge not being null here. Not sure what this is trying to do maybe be unused at this point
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
                BroadcastLayout = new Layout();
                BroadcastLayout.OwnerState = primary;
                primary?.RegisterModel(BroadcastLayout);
                var primaryScripts = primary?.Scripts;
                primaryScripts?.OutputWarning("Loading legacy broadcast layout data");
                using (new LoggingBlock(primaryScripts))
                {
                    if (ActiveGamePackage != null)
                        BroadcastLayout.Load(ActiveGamePackage.Open("broadcast_layout.json", PrimaryState?.PackageInstance?.ActiveVariant), ActiveGamePackage);
                }
            }
        }
        catch (Exception)
        {
        }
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
                NotifyPropertyChanged(nameof(AvailablePackagesGroupedView));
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

    /// <summary>
    /// Groups available packages by game name for display in the Avalonia package manager.
    /// Each entry has a <c>Name</c> (game name) and <c>Items</c> (packages in that group).
    /// Uses the same sorting logic as WPF's RepoEntryGameNameSort and resolves
    /// game display names via PackageManager.FindGame.
    /// </summary>
    public IEnumerable<PackageGroup> AvailablePackagesGroupedView
    {
        get
        {
            var entries = (PackageManager.Instance.AvailablePackages ?? Enumerable.Empty<PackageRepositoryEntry>())
                .Where(e => PackageFilter(e))
                .ToList();

            // Sort using the same logic as WPF's RepoEntryGameNameSort
            entries.Sort((a, b) =>
            {
                var x = PackageManager.Instance.FindGame(a.Game);
                var y = PackageManager.Instance.FindGame(b.Game);

                if (x != null && x.Key.Equals("Other", StringComparison.OrdinalIgnoreCase))
                    return 1;
                if (y != null && y.Key.Equals("Other", StringComparison.OrdinalIgnoreCase))
                    return -1;

                int result;

                result = (x?.SeriesPriority ?? 0).CompareTo(y?.SeriesPriority ?? 0);
                if (result != 0) return result;

                result = CompareStringOrdinal(x?.Series, y?.Series);
                if (result != 0) return result;

                result = (x?.Priority ?? 0).CompareTo(y?.Priority ?? 0);
                if (result != 0) return result;

                result = CompareStringOrdinal(x?.Name, y?.Name);
                if (result != 0) return result;

                result = ComparePreferBool(
                    a.Flags.HasFlag(PackageFlags.Official),
                    b.Flags.HasFlag(PackageFlags.Official));
                if (result != 0) return result;

                result = ComparePreferBool(
                    a.Flags.HasFlag(PackageFlags.Featured),
                    b.Flags.HasFlag(PackageFlags.Featured));
                if (result != 0) return result;

                return CompareStringOrdinal(a.Author, b.Author);
            });

            // Group by resolved game display name (matches WPF's GroupDescription
            // which uses GameNameToActualGameNameConverter)
            return entries
                .GroupBy(e =>
                {
                    var game = PackageManager.Instance.FindGame(e.Game);
                    return game?.Name ?? e.Game;
                })
                .Select(g =>
                {
                    var game = PackageManager.Instance.FindGame(g.Key);
                    return new PackageGroup(g.Key, g, game);
                });
        }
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

    public IEnumerable<IGamePackage> InstalledPackagesView =>
        PackageManager.Instance.InstalledPackages ?? Enumerable.Empty<IGamePackage>();

    /// <summary>
    /// Groups installed packages by game name for display in the Avalonia settings menu.
    /// </summary>
    public IEnumerable<InstalledPackageGroup> InstalledPackagesGroupedView
    {
        get
        {
            var packages = (PackageManager.Instance.InstalledPackages ?? Enumerable.Empty<IGamePackage>()).ToList();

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
                .GroupBy(p =>
                {
                    var game = PackageManager.Instance.FindGame(p.Game);
                    return game?.Name ?? p.Game;
                })
                .Select(g => new InstalledPackageGroup(g.Key, g));
        }
    }

    public class InstalledPackageGroup
    {
        public string Name { get; }
        public IEnumerable<IGamePackage> Items { get; }
        public InstalledPackageGroup(string name, IEnumerable<IGamePackage> items)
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

        PackageManager.Instance.OnGameListDownloaded += PackageManager_OnGameListDownloaded;


        //  Configure auto-refresh for the package manager
        Timer timer = new Timer(TimeSpan.FromMinutes(30).TotalMilliseconds);
        timer.Elapsed += (s, e) => OnRefreshPackageRepositoriesTimer(s, e);
        timer.AutoReset = true;
        timer.Start();

        PackageManager.Instance.OnRepositoryUpdated += PackageManager_OnRepositoryUpdated;
    }

    private void PackageManager_OnRepositoryUpdated(object sender, PackageRepository e)
    {
        OpenPackageDocumentationCommand.RaiseCanExecuteChanged();
    }

    private void OnRefreshPackageRepositoriesTimer(object sender, EventArgs e)
    {
        PackageManager.Instance.RefreshRemoteRepositories();
    }

    private void PackageManager_OnGameListDownloaded(object sender, EventArgs e)
    {
        NotifyPropertyChanged(nameof(AvailablePackagesGroupedView));
        NotifyPropertyChanged(nameof(InstalledPackagesView));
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

    private void RefreshPackageCollectionView()
    {
        NotifyPropertyChanged(nameof(AvailablePackagesGroupedView));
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
                            case PackageRepositoryEntry.PackageStatus.Development:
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
            GamePackage xEntry = (GamePackage)_x;
            GamePackage yEntry = (GamePackage)_y;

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

        // Phase 7.1: notification-service install moved out of
        // InitializeNotifications. PreallocatePrimaryState (called
        // shortly after this from the ctor) is what allocates the
        // primary state's ScriptManager — at this point in the ctor
        // it doesn't exist yet. The actual install moves to the
        // bottom of the ctor (after PreallocatePrimaryState runs).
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
            //  Use the dispatcher here to make sure we're not eating up expiry time during long blocking operations
            //  this call may be nested within.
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
