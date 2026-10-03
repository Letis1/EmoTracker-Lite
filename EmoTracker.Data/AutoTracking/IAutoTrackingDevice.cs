using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace EmoTracker.Data.AutoTracking
{
    public interface IAutoTrackingDevice : IDisposable
    {
        string Id { get; }
        string DisplayName { get; }

        Task ConnectAsync();
        Task DisconnectAsync();
        bool IsConnected { get; }
        event EventHandler<bool> ConnectionStatusChanged;

        Task<(bool success, byte[] data)> ReadAsync(ulong startAddress, int length);

        IReadOnlyList<IProviderOption> Options { get; }
        IReadOnlyList<IProviderOperation> Operations { get; }
    }
}
