using EmoTracker.Data.AutoTracking;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Grpc.Core;
using Serilog;
using SNI;

namespace EmoTracker.Providers.SNI;

public class SniDevice : IAutoTrackingDevice
{
    readonly SniProvider _parentProvider;
    readonly List<IProviderOperation> _operations;
    readonly Lock _connectionLock = new Lock();
    MemoryMapping _detectedMapping = MemoryMapping.Unknown;
    volatile DeviceMemory.DeviceMemoryClient _memoryClient;
    DeviceControl.DeviceControlClient _controlClient;

    public SniDevice(string uri, string displayName, IEnumerable<DeviceCapability> capabilities,
        SniProvider parentProvider)
    {
        Id = uri;
        DisplayName = displayName;
        _parentProvider = parentProvider;

        _operations = [];

        if (capabilities.Contains(DeviceCapability.ResetSystem))
        {
            _operations.Add(new SniProviderOperation("reset_system", "Reset System", () => IsConnected, async () =>
            {
                if (_controlClient is { } client)
                {
                    await client.ResetSystemAsync(new ResetSystemRequest { Uri = Id }, SniProvider.Deadline())
                        .ConfigureAwait(false);
                }
            }));
        }

        if (capabilities.Contains(DeviceCapability.ResetToMenu))
        {
            _operations.Add(new SniProviderOperation("reset_to_menu", "Reset to Menu", () => IsConnected, async () =>
            {
                if (_controlClient is { } client)
                {
                    await client.ResetToMenuAsync(new ResetToMenuRequest { Uri = Id }, SniProvider.Deadline())
                        .ConfigureAwait(false);
                }
            }));
        }
    }

    public string Id { get; }
    public string DisplayName { get; }
    public bool IsConnected => _memoryClient != null;

    static readonly IReadOnlyList<IProviderOption> EmptyOptions = [];
    public IReadOnlyList<IProviderOption> Options => EmptyOptions;
    public IReadOnlyList<IProviderOperation> Operations => _operations;

    public event EventHandler<bool> ConnectionStatusChanged;

    public async Task ConnectAsync()
    {
        if (IsConnected) { return; }

        Log.Debug("[SNI] Connecting to device {DisplayName} ({Uri})...", DisplayName, Id);

        try
        {
            var channel = _parentProvider.Channel;
            if (channel == null)
            {
                Log.Warning("[SNI] Cannot connect — gRPC channel is null");
                return;
            }

            var memoryClient = new DeviceMemory.DeviceMemoryClient(channel);
            var controlClient = new DeviceControl.DeviceControlClient(channel);

            var detectResponse = await memoryClient.MappingDetectAsync(new DetectMemoryMappingRequest
            {
                Uri = Id,
                FallbackMemoryMapping = MemoryMapping.Unknown,
            }, SniProvider.Deadline()).ConfigureAwait(false);

            lock (_connectionLock)
            {
                _controlClient = controlClient;
                _detectedMapping = detectResponse.MemoryMapping;
                _memoryClient = memoryClient;
            }

            Log.Debug("[SNI] Connected to {DisplayName}, detected mapping: {Mapping}", DisplayName, _detectedMapping);
            ConnectionStatusChanged?.Invoke(this, true);
        }
        catch (Exception ex)
        {
            Log.Warning("[SNI] Failed to connect to {DisplayName}: {Message}", DisplayName, ex.Message);
        }
    }

    public Task DisconnectAsync()
    {
        Disconnect();
        return Task.CompletedTask;
    }

    void Disconnect(DeviceMemory.DeviceMemoryClient expectedClient = null)
    {
        lock (_connectionLock)
        {
            if (_memoryClient == null || (expectedClient != null && !ReferenceEquals(_memoryClient, expectedClient)))
            {
                return;
            }

            _memoryClient = null;
            _controlClient = null;
            _detectedMapping = MemoryMapping.Unknown;
        }

        ConnectionStatusChanged?.Invoke(this, false);
    }

    AddressSpace GetAddressSpace()
    {
        var option = _parentProvider.Options.FirstOrDefault(o => o.Key == "address_space");
        if (option?.Value is string val)
        {
            if (val == "SnesABus") { return AddressSpace.SnesAbus; }

            if (val == "Raw") { return AddressSpace.Raw; }
        }

        return AddressSpace.FxPakPro;
    }

    MemoryMapping GetMemoryMapping()
    {
        var option = _parentProvider.Options.FirstOrDefault(o => o.Key == "memory_mapping");
        if (option?.Value is string val)
        {
            switch (val)
            {
                case "HiROM": return MemoryMapping.HiRom;
                case "LoROM": return MemoryMapping.LoRom;
                case "ExHiROM": return MemoryMapping.ExHiRom;
                case "SA1": return MemoryMapping.Sa1;
            }
        }

        return _detectedMapping;
    }

    async Task DetectMappingAsync(DeviceMemory.DeviceMemoryClient memoryClient)
    {
        try
        {
            var response = await memoryClient.MappingDetectAsync(new DetectMemoryMappingRequest
            {
                Uri = Id,
                FallbackMemoryMapping = MemoryMapping.Unknown,
            }, SniProvider.Deadline()).ConfigureAwait(false);

            lock (_connectionLock)
            {
                if (ReferenceEquals(_memoryClient, memoryClient)) { _detectedMapping = response.MemoryMapping; }
            }
            Log.Debug("[SNI] Re-detected mapping: {Mapping}", _detectedMapping);
        }
        catch (Exception ex)
        {
            Log.Warning("[SNI] MappingDetect failed: {Message}", ex.Message);
            if (IsConnectionFailure(ex)) { Disconnect(memoryClient); }
        }
    }

    public async Task<(bool success, byte[] data)> ReadAsync(ulong startAddress, int length)
    {
        var memoryClient = _memoryClient;
        if (memoryClient == null)
        {
            return (false, null);
        }

        try
        {
            var addressSpace = GetAddressSpace();
            var memoryMapping = GetMemoryMapping();

            try
            {
                var response = await memoryClient.SingleReadAsync(new SingleReadMemoryRequest
                {
                    Uri = Id,
                    Request = new ReadMemoryRequest
                    {
                        RequestAddress = (uint)startAddress,
                        RequestAddressSpace = addressSpace,
                        RequestMemoryMapping = memoryMapping,
                        Size = (uint)length,
                    },
                }, SniProvider.Deadline()).ConfigureAwait(false);

                var data = response.Response.Data.ToByteArray();
                Log.Debug("[SNI] Read {Length} bytes from 0x{Address:X6} (space={Space}, mapping={Mapping})", length,
                    startAddress, addressSpace, memoryMapping);
                return (true, data);
            }
            catch (RpcException ex) when (
                ex.Status.Detail.Contains("Unknown memory mapping"))
            {
                Log.Debug("[SNI] Unknown mapping during read, running MappingDetect...");
                await DetectMappingAsync(memoryClient).ConfigureAwait(false);
                if (!ReferenceEquals(_memoryClient, memoryClient)) { return (false, null); }
                memoryMapping = GetMemoryMapping();

                var response = await memoryClient.SingleReadAsync(new SingleReadMemoryRequest
                {
                    Uri = Id,
                    Request = new ReadMemoryRequest
                    {
                        RequestAddress = (uint)startAddress,
                        RequestAddressSpace = addressSpace,
                        RequestMemoryMapping = memoryMapping,
                        Size = (uint)length,
                    },
                }, SniProvider.Deadline()).ConfigureAwait(false);

                var data = response.Response.Data.ToByteArray();
                Log.Debug("[SNI] Read {Length} bytes from 0x{Address:X6} after re-detect (mapping={Mapping})", length,
                    startAddress, memoryMapping);
                return (true, data);
            }
        }
        catch (Exception ex)
        {
            Log.Warning("[SNI] Read failed at 0x{Address:X6} ({Length} bytes): {Message}", startAddress, length,
                ex.Message);
            if (IsConnectionFailure(ex)) { Disconnect(memoryClient); }

            return (false, null);
        }
    }

    static bool IsConnectionFailure(Exception e)
    {
        return e is RpcException
        {
            StatusCode: StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Cancelled
                or StatusCode.NotFound or StatusCode.Unknown or StatusCode.Internal or StatusCode.Aborted
                or StatusCode.ResourceExhausted or StatusCode.DataLoss
        };
    }

    public void Dispose()
    {
        DisconnectAsync().GetAwaiter().GetResult();
    }
}
