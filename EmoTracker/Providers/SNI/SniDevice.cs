using EmoTracker.Data.AutoTracking;
using Google.Protobuf;
using Grpc.Net.Client;
using Serilog;
using SNI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace EmoTracker.Providers.SNI
{
    public class SniDevice : IAutoTrackingDevice
    {
        readonly string mUri;
        readonly string mDisplayName;
        readonly SniProvider mParentProvider;
        readonly List<IProviderOperation> mOperations;

        bool mConnected;
        MemoryMapping mDetectedMapping = MemoryMapping.Unknown;
        DeviceMemory.DeviceMemoryClient mMemoryClient;
        DeviceControl.DeviceControlClient mControlClient;

        public SniDevice(string uri, string displayName, IEnumerable<DeviceCapability> capabilities, SniProvider parentProvider)
        {
            mUri = uri;
            mDisplayName = displayName;
            mParentProvider = parentProvider;

            mOperations = new List<IProviderOperation>();

            if (capabilities.Contains(DeviceCapability.ResetSystem))
                mOperations.Add(new SniProviderOperation("reset_system", "Reset System", () => mConnected, async () =>
                {
                    if (mControlClient != null)
                        await mControlClient.ResetSystemAsync(new ResetSystemRequest { Uri = mUri }, SniProvider.Deadline()).ConfigureAwait(false);
                }));

            if (capabilities.Contains(DeviceCapability.ResetToMenu))
                mOperations.Add(new SniProviderOperation("reset_to_menu", "Reset to Menu", () => mConnected, async () =>
                {
                    if (mControlClient != null)
                        await mControlClient.ResetToMenuAsync(new ResetToMenuRequest { Uri = mUri }, SniProvider.Deadline()).ConfigureAwait(false);
                }));
        }

        public string Id => mUri;
        public string DisplayName => mDisplayName;
        public bool IsConnected => mConnected;

        static readonly IReadOnlyList<IProviderOption> EmptyOptions = Array.Empty<IProviderOption>();
        public IReadOnlyList<IProviderOption> Options => EmptyOptions;
        public IReadOnlyList<IProviderOperation> Operations => mOperations;

        public event EventHandler<bool> ConnectionStatusChanged;

        public async Task ConnectAsync()
        {
            if (mConnected)
                return;

            Log.Debug("[SNI] Connecting to device {DisplayName} ({Uri})...", mDisplayName, mUri);

            try
            {
                GrpcChannel channel = mParentProvider.Channel;
                if (channel == null)
                {
                    Log.Warning("[SNI] Cannot connect — gRPC channel is null");
                    return;
                }

                mMemoryClient = new DeviceMemory.DeviceMemoryClient(channel);
                mControlClient = new DeviceControl.DeviceControlClient(channel);

                var detectResponse = await mMemoryClient.MappingDetectAsync(new DetectMemoryMappingRequest
                {
                    Uri = mUri,
                    FallbackMemoryMapping = MemoryMapping.Unknown
                }, SniProvider.Deadline()).ConfigureAwait(false);

                mDetectedMapping = detectResponse.MemoryMapping;
                Log.Debug("[SNI] Connected to {DisplayName}, detected mapping: {Mapping}", mDisplayName, mDetectedMapping);
                mConnected = true;
                ConnectionStatusChanged?.Invoke(this, true);
            }
            catch (Exception ex)
            {
                Log.Warning("[SNI] Failed to connect to {DisplayName}: {Message}", mDisplayName, ex.Message);
                mConnected = false;
                ConnectionStatusChanged?.Invoke(this, false);
            }
        }

        public Task DisconnectAsync()
        {
            Log.Debug("[SNI] Disconnecting from device {DisplayName}", mDisplayName);
            mMemoryClient = null;
            mControlClient = null;
            mConnected = false;
            mDetectedMapping = MemoryMapping.Unknown;
            ConnectionStatusChanged?.Invoke(this, false);
            return Task.CompletedTask;
        }

        AddressSpace GetAddressSpace()
        {
            var option = mParentProvider.Options.FirstOrDefault(o => o.Key == "address_space");
            if (option?.Value is string val)
            {
                if (val == "SnesABus") return AddressSpace.SnesAbus;
                if (val == "Raw") return AddressSpace.Raw;
            }
            return AddressSpace.FxPakPro;
        }

        MemoryMapping GetMemoryMapping()
        {
            var option = mParentProvider.Options.FirstOrDefault(o => o.Key == "memory_mapping");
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
            return mDetectedMapping;
        }

        async Task DetectMappingAsync()
        {
            if (mMemoryClient == null)
                return;

            try
            {
                var response = await mMemoryClient.MappingDetectAsync(new DetectMemoryMappingRequest
                {
                    Uri = mUri,
                    FallbackMemoryMapping = MemoryMapping.Unknown
                }, SniProvider.Deadline()).ConfigureAwait(false);

                mDetectedMapping = response.MemoryMapping;
                Log.Debug("[SNI] Re-detected mapping: {Mapping}", mDetectedMapping);
            }
            catch (Exception ex)
            {
                Log.Warning("[SNI] MappingDetect failed: {Message}", ex.Message);
            }
        }

        public async Task<(bool success, byte[] data)> ReadAsync(ulong startAddress, int length)
        {
            if (mMemoryClient == null || !mConnected)
                return (false, null);

            try
            {
                var addressSpace = GetAddressSpace();
                var memoryMapping = GetMemoryMapping();

                try
                {
                    var response = await mMemoryClient.SingleReadAsync(new SingleReadMemoryRequest
                    {
                        Uri = mUri,
                        Request = new ReadMemoryRequest
                        {
                            RequestAddress = (uint)startAddress,
                            RequestAddressSpace = addressSpace,
                            RequestMemoryMapping = memoryMapping,
                            Size = (uint)length
                        }
                    }, SniProvider.Deadline()).ConfigureAwait(false);

                    byte[] data = response.Response.Data.ToByteArray();
                    Log.Debug("[SNI] Read {Length} bytes from 0x{Address:X6} (space={Space}, mapping={Mapping})", length, startAddress, addressSpace, memoryMapping);
                    return (true, data);
                }
                catch (Grpc.Core.RpcException ex) when (ex.Status.Detail != null && ex.Status.Detail.Contains("Unknown memory mapping"))
                {
                    Log.Debug("[SNI] Unknown mapping during read, running MappingDetect...");
                    await DetectMappingAsync().ConfigureAwait(false);
                    memoryMapping = GetMemoryMapping();

                    var response = await mMemoryClient.SingleReadAsync(new SingleReadMemoryRequest
                    {
                        Uri = mUri,
                        Request = new ReadMemoryRequest
                        {
                            RequestAddress = (uint)startAddress,
                            RequestAddressSpace = addressSpace,
                            RequestMemoryMapping = memoryMapping,
                            Size = (uint)length
                        }
                    }, SniProvider.Deadline()).ConfigureAwait(false);

                    byte[] data = response.Response.Data.ToByteArray();
                    Log.Debug("[SNI] Read {Length} bytes from 0x{Address:X6} after re-detect (mapping={Mapping})", length, startAddress, memoryMapping);
                    return (true, data);
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[SNI] Read failed at 0x{Address:X6} ({Length} bytes): {Message}", startAddress, length, ex.Message);
                return (false, null);
            }
        }

        public void Dispose()
        {
            DisconnectAsync().GetAwaiter().GetResult();
        }
    }
}
