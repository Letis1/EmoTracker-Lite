using EmoTracker.Core;
using EmoTracker.Core.Services;
using EmoTracker.Data;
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

namespace EmoTracker.Data.AutoTracking
{
    public class AutoTracker : ObservableObject, IDisposable
    {
        TrackerState mState;
        public TrackerState State => mState;

        internal AutoTracker(TrackerState state)
        {
            StartCommand = new DelegateCommand(StartAutoTracking, CanStartAutoTracking);
            StopCommand = new DelegateCommand(StopAutoTracking, CanStopAutoTracking);
            SetProviderCommand = new DelegateCommand(SetProvider);
            SetDeviceCommand = new DelegateCommand(SetDevice);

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
        }

        void Detach()
        {
            PackageLoader.OnPackageLoadStarting -= OnAnyPackageLoadStarting;
            PackageLoader.OnPackageLoadComplete -= OnAnyPackageLoadComplete;
            if (mState?.Scripts != null)
                mState.Scripts.PropertyChanged -= OnScriptsPropertyChanged;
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

        static void DisconnectInBackground(IAutoTrackingProvider provider)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await provider.DisconnectAsync().ConfigureAwait(false);
                }
                catch (Exception e)
                {
                    Log.Warn(e, "Disconnecting the auto tracking provider failed");
                }
            });
        }

        void DisposeProviders()
        {
            foreach (var provider in mApplicableProviders)
            {
                try { provider?.Dispose(); } catch { }
            }
            mApplicableProviders.Clear();
        }

        void OnAnyPackageLoadStarting(object sender, EmoTracker.Data.Sessions.PackageLoader.PackageLoadEventArgs e)
        {
            if (e == null) return;
            if (!ReferenceEquals(e.Target, mState)) return;

            StopAutoTracking();
            Clear();

            NotifyPropertyChanged(nameof(Active));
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
        }

        void OnScriptsPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ScriptManager.MemorySegments)
                || e.PropertyName == nameof(ScriptManager.MemoryTimers))
            {
                NotifyPropertyChanged(nameof(Active));
            }
        }

        protected override void NotifyPropertyChanged(
            [System.Runtime.CompilerServices.CallerMemberName] string propertyName = null
        )
        {
            mState?.RecordChange(this);
            base.NotifyPropertyChanged(propertyName);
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
            TrackerDispatch.Post(() =>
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
                AbandonPendingMemoryUpdate();

                IAutoTrackingProvider prev = mActiveProvider;
                if (SetProperty(ref mActiveProvider, value))
                {
                    if (prev != null)
                    {
                        prev.ConnectionStatusChanged -= ActiveProvider_ConnectionStatusChanged;
                        DisconnectInBackground(prev);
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

        public ConnectorTypeDesc SelectedConnectorType
        {
            get
            {
                IAutoTrackingProvider provider = ActiveProvider ?? SelectedProvider;
                return provider == null ? null : new ConnectorTypeDesc(provider.ConnectorName);
            }
        }

        private void ActiveProvider_ConnectionStatusChanged(object sender, bool connected)
        {
            TrackerDispatch.Post(() =>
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
                    using (mState?.Activity.Begin("Reading memory"))
                    {
                        if (ActiveProvider.Read8(address, out val)) { return val; }
                    }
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
                    using (mState?.Activity.Begin("Reading memory"))
                    {
                        if (ActiveProvider.Read16(address, out val)) { return val; }
                    }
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
            AbandonPendingMemoryUpdate();
            bool bWasActive = ActiveProvider != null;
            ActiveProvider = null;

            if (bWasActive && mState != null)
                mState.Scripts.InvokeStandardCallback(StandardCallback.AutoTrackerStopped);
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
                            mState.Scripts.InvokeStandardCallback(StandardCallback.AutoTrackerStarted);
                    }
                    catch
                    {
                    }
                }
            }
        }

        System.Timers.Timer mUpdateTimer;
        Task mActiveUpdateTask = null;
        int mActiveUpdateGeneration;
        volatile int mUpdateGeneration;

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

        private bool HasPendingMemoryUpdate() =>
            mActiveUpdateTask != null && mActiveUpdateGeneration == mUpdateGeneration;

        // A read on an unresponsive device finishes whenever the device gives up. Waiting for it would
        // block the tracker, so the read is left running and its result is dropped.
        void AbandonPendingMemoryUpdate()
        {
            unchecked
            {
                mUpdateGeneration++;
            }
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
                int generation = mUpdateGeneration;

                if (providerInstance != null && !providerInstance.IsConnected)
                {
                    TrackerDispatch.Post(() => StopAutoTracking());
                    Error = true;
                    return;
                }

                mActiveUpdateGeneration = generation;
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
                        TrackerDispatch.Post(() =>
                        {
                            if (generation != mUpdateGeneration) { return; }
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
            AbandonPendingMemoryUpdate();
            lock (this)
            {
                mPendingMemoryUpdateTasks.Clear();
            }
        }

        public override void Dispose()
        {
            if (mState != null)
                Detach();
            base.Dispose();
        }
    }
}
