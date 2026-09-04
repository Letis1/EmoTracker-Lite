using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Core.Services;
using EmoTracker.Data;
using EmoTracker.Data.AutoTracking;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Scripting;
using EmoTracker.Data.Sessions;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading.Tasks;

namespace EmoTracker.Extensions.AutoTracker
{
    public class AutoTrackerExtension : ObservableObject, IExtension, IDisposable
    {
        public string Name => "Auto Tracking";
        public string UID => "emotracker_auto_tracking";
        public int Priority => -100;

        TrackerState mState;
        public TrackerState State => mState;

        public AutoTrackerExtension()
        {
            StartCommand = new DelegateCommand(StartAutoTracking, CanStartAutoTracking);
            StopCommand = new DelegateCommand(StopAutoTracking, CanStopAutoTracking);
            SetProviderCommand = new DelegateCommand(SetProvider);
            SetDeviceCommand = new DelegateCommand(SetDevice);
        }

        public void OnAttachedToState(TrackerState state)
        {
            mState = state ?? throw new ArgumentNullException(nameof(state));

            state.Scripts.SetGlobalObject("AutoTracker", this);

            PackageLoader.OnPackageLoadStarting += OnAnyPackageLoadStarting;
            PackageLoader.OnPackageLoadComplete += OnAnyPackageLoadComplete;

            state.Scripts.PropertyChanged += OnScriptsPropertyChanged;

            var pkg = state.PackageInstance?.GamePackage;
            if (pkg != null)
                ActivePlatform = pkg.Platform;

            BootTimer();

            NotifyPropertyChanged(nameof(Active));
            NotifyPropertyChanged(nameof(StatusBarControl));
        }

        public void OnDetachedFromState(TrackerState state)
        {
            PackageLoader.OnPackageLoadStarting -= OnAnyPackageLoadStarting;
            PackageLoader.OnPackageLoadComplete -= OnAnyPackageLoadComplete;
            if (state?.Scripts != null)
                state.Scripts.PropertyChanged -= OnScriptsPropertyChanged;
            StopAutoTracking();
            if (mSelectedProvider != null)
            {
                mSelectedProvider.AvailableDevicesChanged -= SelectedProvider_AvailableDevicesChanged;
                mSelectedProvider = null;
            }
            DisposeProviders();
            Clear();
            Error = false;
            DisposeTimer();
            mState = null;
        }

        void DisposeProviders()
        {
            foreach (var provider in mApplicableProviders)
            {
                try { provider?.Dispose(); } catch { }
            }
            mApplicableProviders.Clear();
        }

        public object StatusBarControl
            => Active ? new AutoTrackerExtensionView { DataContext = this } : null;

        void OnAnyPackageLoadStarting(object sender, EmoTracker.Data.Sessions.PackageLoader.PackageLoadEventArgs e)
        {
            if (e == null) return;
            if (!ReferenceEquals(e.Target, mState)) return;

            StopAutoTracking();
            Clear();

            NotifyPropertyChanged(nameof(Active));
            NotifyPropertyChanged(nameof(StatusBarControl));
        }

        void OnAnyPackageLoadComplete(object sender, EmoTracker.Data.Sessions.PackageLoader.PackageLoadEventArgs e)
        {
            if (e == null) return;
            if (!ReferenceEquals(e.Target, mState)) return;

            if (e.Package != null)
                ActivePlatform = e.Package.Platform;
            else
                ActivePlatform = default;

            NotifyPropertyChanged(nameof(Active));
            NotifyPropertyChanged(nameof(StatusBarControl));
        }

        void OnScriptsPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ScriptManager.MemorySegments)
                || e.PropertyName == nameof(ScriptManager.MemoryTimers))
            {
                NotifyPropertyChanged(nameof(Active));
                NotifyPropertyChanged(nameof(StatusBarControl));
            }
        }

        public bool Active
        {
            get
            {
                if (mApplicableProviders.Count == 0) return false;
                var scripts = mState?.Scripts;
                if (scripts == null) return false;
                return scripts.MemorySegments.Count > 0 || scripts.MemoryTimers.Count > 0;
            }
        }

        bool mbError = false;
        public bool Error
        {
            get { return mbError; }
            private set { SetProperty(ref mbError, value); }
        }

        bool mbConnected = false;
        public bool Connected
        {
            get { return mbConnected; }
            private set { SetProperty(ref mbConnected, value); }
        }

        GamePlatform mActivePlatform;
        public GamePlatform ActivePlatform
        {
            get { return mActivePlatform; }
            private set
            {
                if (SetProperty(ref mActivePlatform, value))
                {
                    DisposeProviders();

                    var pkg = mState?.PackageInstance?.GamePackage;
                    if (pkg != null)
                    {
                        var providers = AutoTrackingProviderRegistry.Instance.GetProvidersForPack(pkg);
                        foreach (var provider in providers)
                            mApplicableProviders.Add(provider);
                    }
                    NotifyPropertyChanged(nameof(ApplicableProviders));
                    NotifyPropertyChanged(nameof(Active));
                    NotifyPropertyChanged(nameof(StatusBarControl));
                }
            }
        }

        ObservableCollection<IAutoTrackingProvider> mApplicableProviders = new ObservableCollection<IAutoTrackingProvider>();
        public IEnumerable<IAutoTrackingProvider> ApplicableProviders => mApplicableProviders;

        IAutoTrackingProvider mSelectedProvider;
        public IAutoTrackingProvider SelectedProvider
        {
            get { return mSelectedProvider; }
            private set
            {
                var prev = mSelectedProvider;
                if (SetProperty(ref mSelectedProvider, value))
                {
                    if (prev != null)
                        prev.AvailableDevicesChanged -= SelectedProvider_AvailableDevicesChanged;

                    if (mSelectedProvider != null)
                        mSelectedProvider.AvailableDevicesChanged += SelectedProvider_AvailableDevicesChanged;

                    InvalidateCommandAvailability();
                }
            }
        }

        private void SelectedProvider_AvailableDevicesChanged(object sender, EventArgs e)
        {
            Dispatch.BeginInvoke(() =>
            {
                if (SelectedProvider != null && SelectedProvider.DefaultDevice == null && SelectedProvider.AvailableDevices.Count > 0)
                    SelectedProvider.DefaultDevice = SelectedProvider.AvailableDevices[0];

                InvalidateCommandAvailability();
                NotifyPropertyChanged(nameof(SelectedProvider));
            });
        }

        IAutoTrackingProvider mActiveProvider;
        public IAutoTrackingProvider ActiveProvider
        {
            get { return mActiveProvider; }
            private set
            {
                Connected = false;
                WaitForPendingMemoryUpdate();

                IAutoTrackingProvider prev = mActiveProvider;
                if (SetProperty(ref mActiveProvider, value))
                {
                    if (prev != null)
                    {
                        prev.ConnectionStatusChanged -= ActiveProvider_ConnectionStatusChanged;
                        prev.DisconnectAsync().GetAwaiter().GetResult();
                    }

                    if (mActiveProvider != null)
                    {
                        Connected = mActiveProvider.IsConnected;
                        mActiveProvider.ConnectionStatusChanged += ActiveProvider_ConnectionStatusChanged;
                    }

                    InvalidateCommandAvailability();
                }
            }
        }

        public IAutoTrackingProvider ActiveConnector => ActiveProvider;

        private void ActiveProvider_ConnectionStatusChanged(object sender, bool connected)
        {
            Dispatch.BeginInvoke(() =>
            {
                if (mActiveProvider != null)
                    Connected = connected;
            });
        }

        public byte ReadU8(ulong address, byte defaultVal = 0)
        {
            try
            {
                if (ActiveProvider != null && Connected)
                {
                    byte val = defaultVal;
                    if (ActiveProvider.Read8(address, out val))
                        return val;
                }
            }
            catch (Exception e)
            {
                mState?.Scripts?.OutputError("Error occurred during raw byte read via AutoTracker");
                mState?.Scripts?.OutputException(e);
            }
            return defaultVal;
        }

        public sbyte Read8(ulong address, sbyte defaultVal = 0)
            => unchecked((sbyte)ReadU8(address, unchecked((byte)defaultVal)));

        public ushort ReadU16(ulong address, ushort defaultVal = 0)
        {
            try
            {
                if (ActiveProvider != null && Connected)
                {
                    ushort val = defaultVal;
                    if (ActiveProvider.Read16(address, out val))
                        return val;
                }
            }
            catch (Exception e)
            {
                mState?.Scripts?.OutputError("Error occurred during raw word read via AutoTracker");
                mState?.Scripts?.OutputException(e);
            }
            return defaultVal;
        }

        public short Read16(ulong address, short defaultVal = 0)
            => unchecked((short)ReadU16(address, unchecked((ushort)defaultVal)));

        public DelegateCommand StartCommand { get; }
        public DelegateCommand StopCommand { get; }
        public DelegateCommand SetProviderCommand { get; }
        public DelegateCommand SetDeviceCommand { get; }

        void InvalidateCommandAvailability()
        {
            StartCommand.RaiseCanExecuteChanged();
            StopCommand.RaiseCanExecuteChanged();
        }

        private async void SetProvider(object obj)
        {
            IAutoTrackingProvider provider = obj as IAutoTrackingProvider;
            if (provider != null)
            {
                SelectedProvider = provider;
                await provider.RefreshDevicesAsync();

                if (provider.DefaultDevice == null && provider.AvailableDevices.Count > 0)
                    provider.DefaultDevice = provider.AvailableDevices[0];

                InvalidateCommandAvailability();
                NotifyPropertyChanged(nameof(SelectedProvider));
            }
        }

        private void SetDevice(object obj)
        {
            IAutoTrackingDevice device = obj as IAutoTrackingDevice;
            if (device != null && SelectedProvider != null)
            {
                SelectedProvider.DefaultDevice = device;
                if (CanStartAutoTracking())
                    StartAutoTracking();
            }
        }

        private bool CanStopAutoTracking(object obj = null) => ActiveProvider != null;

        private void StopAutoTracking(object obj = null)
        {
            WaitForPendingMemoryUpdate();
            bool bWasActive = ActiveProvider != null;
            ActiveProvider = null;

            if (bWasActive && mState != null)
                ((IScriptManager)mState.Scripts).InvokeStandardCallback(StandardCallback.AutoTrackerStopped);
        }

        private bool CanStartAutoTracking(object obj = null)
            => ActiveProvider == null && SelectedProvider != null && SelectedProvider.DefaultDevice != null;

        private async void StartAutoTracking(object obj = null)
        {
            if (CanStartAutoTracking(obj))
            {
                if (SelectedProvider != null)
                {
                    var scripts = mState?.Scripts;
                    if (scripts != null)
                    {
                        foreach (var seg in scripts.MemorySegments) seg.MarkDirty();
                        foreach (var t in scripts.MemoryTimers) t.MarkDirty();
                    }

                    try
                    {
                        await SelectedProvider.ConnectAsync();
                        ActiveProvider = SelectedProvider;
                        if (mState != null)
                            ((IScriptManager)mState.Scripts).InvokeStandardCallback(StandardCallback.AutoTrackerStarted);
                    }
                    catch
                    {
                    }
                }
            }
        }

        System.Timers.Timer mUpdateTimer;
        Task mActiveUpdateTask = null;

        void BootTimer()
        {
            if (mUpdateTimer != null) return;
            mUpdateTimer = new System.Timers.Timer(30);
            mUpdateTimer.Elapsed += (s, e) => UpdateMemoryHooks(s, e);
            mUpdateTimer.AutoReset = true;
            mUpdateTimer.Start();
        }

        void DisposeTimer()
        {
            if (mUpdateTimer != null)
            {
                mUpdateTimer.Stop();
                mUpdateTimer.Dispose();
                mUpdateTimer = null;
            }
        }

        private bool HasPendingMemoryUpdate() => mActiveUpdateTask != null;

        public void WaitForPendingMemoryUpdate()
        {
            if (mActiveUpdateTask != null)
                mActiveUpdateTask.Wait(1000);
            mActiveUpdateTask = null;
        }

        private void UpdateMemoryHooks(object sender, EventArgs e)
        {
            DateTime now = DateTime.Now;
            if (HasPendingMemoryUpdate()) return;

            if (ActiveProvider != null && Connected)
            {
                var scripts = mState?.Scripts;
                if (scripts != null)
                {
                    foreach (var seg in scripts.MemorySegments)
                    {
                        if (seg.ShouldUpdate(now))
                            PushPendingMemoryUpdate(seg);
                    }
                    foreach (var t in scripts.MemoryTimers)
                    {
                        if (t.ShouldUpdate(now))
                            PushPendingMemoryUpdate(t);
                    }
                }

                PackageManager.Game game = null;
                var packForGame = mState?.PackageInstance?.GamePackage;
                if (packForGame != null)
                {
                    PackageManager.Game gameInstance = PackageManager.Instance.FindGame(packForGame.Game);
                    if (gameInstance != PackageManager.Instance.DefaultGame)
                        game = gameInstance;
                }

                var providerInstance = ActiveProvider;

                if (providerInstance != null && !providerInstance.IsConnected)
                {
                    Dispatch.BeginInvoke(() => StopAutoTracking());
                    Error = true;
                    return;
                }

                mActiveUpdateTask = Task.Run(() =>
                {
                    bool bError = false;
                    try
                    {
                        int countAtStart = GetPendingMemoryUpdateCount();
                        Stopwatch sw = new Stopwatch();
                        sw.Start();

                        int count = 0;
                        while (count < countAtStart && sw.ElapsedMilliseconds < 30)
                        {
                            IUpdateWithConnector update = PopPendingMemoryUpdate();
                            if (update != null)
                            {
                                if (update.UpdateWithConnector(providerInstance, game) != MemoryUpdateResult.Success)
                                    bError = true;
                                ++count;
                            }
                            else
                                break;
                        }
                    }
                    finally
                    {
                        Dispatch.BeginInvoke(() =>
                        {
                            Error = bError;
                            mActiveUpdateTask = null;
                        });
                    }
                });
            }
        }

        readonly Queue<IUpdateWithConnector> mPendingMemoryUpdateTasks = new Queue<IUpdateWithConnector>();

        void PushPendingMemoryUpdate(IUpdateWithConnector update)
        {
            lock (mPendingMemoryUpdateTasks)
            {
                if (!mPendingMemoryUpdateTasks.Contains(update))
                    mPendingMemoryUpdateTasks.Enqueue(update);
            }
        }

        int GetPendingMemoryUpdateCount()
        {
            lock (mPendingMemoryUpdateTasks)
                return mPendingMemoryUpdateTasks.Count;
        }

        IUpdateWithConnector PopPendingMemoryUpdate()
        {
            lock (mPendingMemoryUpdateTasks)
            {
                try
                {
                    if (mPendingMemoryUpdateTasks.Count > 0)
                        return mPendingMemoryUpdateTasks.Dequeue();
                    else
                        return null;
                }
                catch
                {
                    return null;
                }
            }
        }

        void Clear()
        {
            WaitForPendingMemoryUpdate();
            lock (this)
            {
                mPendingMemoryUpdateTasks.Clear();
            }
        }

        public override void Dispose()
        {
            if (mState != null)
                OnDetachedFromState(mState);
            base.Dispose();
        }
    }
}
