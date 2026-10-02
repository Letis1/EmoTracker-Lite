#nullable enable
using EmoTracker.Core;
using EmoTracker.Core.Services;
using System;
using System.Threading.Tasks;

namespace EmoTracker.Data.AutoTracking;

// The connection to an emulator or console lives as long as the app, so resetting or reloading a pack keeps it.
// Only the tracker state that uses it reads memory through it. All members run on the tracker thread.
public sealed class AutoTrackerConnection : ObservableObject
{
    IAutoTrackingProvider? _activeProvider;
    bool _connected;
    IAutoTrackingProvider? _selectedProvider;
    AutoTracker? _user;

    public static AutoTrackerConnection Instance { get; } = new AutoTrackerConnection();

    public IAutoTrackingProvider? ActiveProvider => _activeProvider;

    public bool Connected => _connected;

    public IAutoTrackingProvider? SelectedProvider => _selectedProvider;

    public AutoTracker? User => _user;

    public bool CanStart => _activeProvider == null && _selectedProvider?.DefaultDevice != null;

    public void Use(AutoTracker autoTracker)
    {
        if (ReferenceEquals(_user, autoTracker)) { return; }

        _user = autoTracker;
        if (_activeProvider != null && !autoTracker.Supports(_activeProvider))
        {
            Stop();
        }
        if (_selectedProvider != null && !autoTracker.Supports(_selectedProvider))
        {
            SetSelectedProvider(null);
        }
        if (_activeProvider != null)
        {
            autoTracker.OnConnectionStarted();
        }
        NotifyPropertyChanged(nameof(User));
    }

    // A state hands over to its successor before it closes, so a release by the user means no tracker is left,
    // as after uninstalling the open pack. Nothing reads memory then, so the connection and the device scan stop.
    public void Release(AutoTracker autoTracker)
    {
        if (!ReferenceEquals(_user, autoTracker)) { return; }

        Stop();
        SetSelectedProvider(null);
        _user = null;
        NotifyPropertyChanged(nameof(User));
    }

    public async Task SelectProviderAsync(IAutoTrackingProvider provider)
    {
        SetSelectedProvider(provider);
        await provider.RefreshDevicesAsync();
        if (provider.DefaultDevice == null && provider.AvailableDevices.Count > 0)
        {
            provider.DefaultDevice = provider.AvailableDevices[0];
        }
        NotifySelectionChanged();
    }

    public void SelectDevice(IAutoTrackingDevice device)
    {
        if (_selectedProvider == null) { return; }

        _selectedProvider.DefaultDevice = device;
        NotifySelectionChanged();
        if (CanStart)
        {
            _ = StartAsync();
        }
    }

    public async Task StartAsync()
    {
        if (!CanStart) { return; }

        IAutoTrackingProvider provider = _selectedProvider!;
        try
        {
            await provider.ConnectAsync();
        }
        catch (Exception e)
        {
            Log.Warn(e, "Connecting to {0} failed", provider.DisplayName);
            return;
        }
        if (_activeProvider != null || !ReferenceEquals(_selectedProvider, provider)) { return; }

        SetActiveProvider(provider);
        _user?.OnConnectionStarted();
    }

    public void Stop()
    {
        if (_activeProvider == null) { return; }

        SetActiveProvider(null);
        _user?.OnConnectionStopped();
    }

    public void Shutdown()
    {
        Stop();
        foreach (IAutoTrackingProvider provider in AutoTrackingProviderRegistry.Instance.Providers)
        {
            try
            {
                provider.Dispose();
            }
            catch (Exception e)
            {
                Log.Warn(e, "Disposing the auto tracking provider {0} failed", provider.DisplayName);
            }
        }
    }

    void SetActiveProvider(IAutoTrackingProvider? provider)
    {
        IAutoTrackingProvider? previous = _activeProvider;
        if (ReferenceEquals(previous, provider)) { return; }

        _activeProvider = provider;
        if (previous != null)
        {
            previous.ConnectionStatusChanged -= OnConnectionStatusChanged;
            DisconnectInBackground(previous);
            StopScanningIfUnused(previous);
        }
        if (provider != null)
        {
            provider.ConnectionStatusChanged += OnConnectionStatusChanged;
        }
        SetConnected(provider?.IsConnected ?? false);
        NotifyPropertyChanged(nameof(ActiveProvider));
        NotifyPropertyChanged(nameof(CanStart));
    }

    void SetSelectedProvider(IAutoTrackingProvider? provider)
    {
        IAutoTrackingProvider? previous = _selectedProvider;
        if (ReferenceEquals(previous, provider)) { return; }

        _selectedProvider = provider;
        if (previous != null)
        {
            previous.AvailableDevicesChanged -= OnAvailableDevicesChanged;
            StopScanningIfUnused(previous);
        }
        if (provider != null)
        {
            provider.AvailableDevicesChanged += OnAvailableDevicesChanged;
        }
        NotifySelectionChanged();
    }

    void StopScanningIfUnused(IAutoTrackingProvider provider)
    {
        if (ReferenceEquals(provider, _selectedProvider) || ReferenceEquals(provider, _activeProvider)) { return; }

        provider.StopScanning();
    }

    void NotifySelectionChanged()
    {
        NotifyPropertyChanged(nameof(SelectedProvider));
        NotifyPropertyChanged(nameof(CanStart));
    }

    void SetConnected(bool connected)
    {
        if (_connected == connected) { return; }

        _connected = connected;
        NotifyPropertyChanged(nameof(Connected));
    }

    void OnConnectionStatusChanged(object? sender, bool connected) =>
        TrackerDispatch.Post(() =>
        {
            if (_activeProvider != null)
            {
                SetConnected(connected);
            }
        });

    void OnAvailableDevicesChanged(object? sender, EventArgs e) =>
        TrackerDispatch.Post(() =>
        {
            IAutoTrackingProvider? provider = _selectedProvider;
            if (provider != null && provider.DefaultDevice == null && provider.AvailableDevices.Count > 0)
            {
                provider.DefaultDevice = provider.AvailableDevices[0];
            }
            NotifySelectionChanged();
        });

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
}
