using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using EmoTracker.Data.Packages;

namespace EmoTracker.Data.AutoTracking
{
    public interface IAutoTrackingProvider : IDisposable
    {
        string UID { get; }
        string DisplayName { get; }

        // What pack scripts read as AutoTracker.SelectedConnectorType.Name.
        string ConnectorName { get; }
        IReadOnlyList<GamePlatform> SupportedPlatforms { get; }

        // Refreshing starts a periodic device scan, which runs until StopScanning.
        Task RefreshDevicesAsync();
        void StopScanning();
        IReadOnlyList<IAutoTrackingDevice> AvailableDevices { get; }

        IAutoTrackingDevice DefaultDevice { get; set; }

        Task ConnectAsync();
        Task DisconnectAsync();
        bool IsConnected { get; }
        event EventHandler<bool> ConnectionStatusChanged;

        event EventHandler AvailableDevicesChanged;

        IReadOnlyList<IProviderOption> Options { get; }
        IReadOnlyList<IProviderOperation> Operations { get; }
    }
}
