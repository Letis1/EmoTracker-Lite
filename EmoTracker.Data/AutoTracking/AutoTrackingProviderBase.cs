using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using EmoTracker.Data.Packages;

namespace EmoTracker.Data.AutoTracking
{
    public abstract class AutoTrackingProviderBase : IAutoTrackingProvider
    {
        public abstract string UID { get; }
        public abstract string DisplayName { get; }
        public virtual string ConnectorName => DisplayName;
        public abstract IReadOnlyList<GamePlatform> SupportedPlatforms { get; }

        public abstract Task RefreshDevicesAsync();
        public virtual void StopScanning() { }
        public abstract IReadOnlyList<IAutoTrackingDevice> AvailableDevices { get; }

        public abstract IAutoTrackingDevice DefaultDevice { get; set; }

        public abstract IReadOnlyList<IProviderOption> Options { get; }
        public abstract IReadOnlyList<IProviderOperation> Operations { get; }

        public virtual Task ConnectAsync()
        {
            return DefaultDevice?.ConnectAsync() ?? Task.CompletedTask;
        }

        public virtual Task DisconnectAsync()
        {
            return DefaultDevice?.DisconnectAsync() ?? Task.CompletedTask;
        }

        public virtual bool IsConnected => DefaultDevice?.IsConnected ?? false;

        public virtual event EventHandler<bool> ConnectionStatusChanged
        {
            add { if (DefaultDevice != null) DefaultDevice.ConnectionStatusChanged += value; }
            remove { if (DefaultDevice != null) DefaultDevice.ConnectionStatusChanged -= value; }
        }

        public virtual event EventHandler AvailableDevicesChanged { add { } remove { } }

        public virtual void Dispose()
        {
            foreach (var device in AvailableDevices)
            {
                device.Dispose();
            }
        }
    }
}
