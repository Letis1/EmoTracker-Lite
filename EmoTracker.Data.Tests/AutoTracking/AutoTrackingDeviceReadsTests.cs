using EmoTracker.Data.AutoTracking;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;

namespace EmoTracker.Data.Tests.AutoTracking;

public class AutoTrackingDeviceReadsTests
{
    [Fact]
    public void Word_reads_are_little_endian()
    {
        var device = new ScriptedDevice(true, [0x34, 0x12]);

        Assert.True(device.Read16(0x7E0000, out var value));
        Assert.Equal(0x1234, value);
    }

    [Fact]
    public void A_reply_shorter_than_the_value_fails_the_read()
    {
        var device = new ScriptedDevice(true, [0x34]);

        Assert.False(device.Read16(0x7E0000, out var value));
        Assert.Equal(0, value);
    }

    [Fact]
    public void A_failed_reply_fails_the_read()
    {
        var device = new ScriptedDevice(false, [0x01]);

        Assert.False(device.Read8(0x7E0000, out var value));
        Assert.Equal(0, value);
    }

    [Fact]
    public void A_block_read_copies_what_arrived()
    {
        var device = new ScriptedDevice(true, [0x01, 0x02]);
        byte[] buffer = [0xFF, 0xFF, 0xFF];

        Assert.True(device.Read(0x7E0000, buffer));
        Assert.Equal([0x01, 0x02, 0xFF], buffer);
    }

    sealed class ScriptedDevice(bool success, byte[] data) : IAutoTrackingDevice
    {
        public string Id => "scripted";
        public string DisplayName => "Scripted";
        public bool IsConnected => true;

        public event EventHandler<bool>? ConnectionStatusChanged
        {
            add { }
            remove { }
        }

        public IReadOnlyList<IProviderOption> Options => [];
        public IReadOnlyList<IProviderOperation> Operations => [];

        public Task ConnectAsync()
        {
            return Task.CompletedTask;
        }

        public Task DisconnectAsync()
        {
            return Task.CompletedTask;
        }

        public Task<(bool success, byte[] data)> ReadAsync(ulong startAddress, int length)
        {
            return Task.FromResult((success, data));
        }

        public void Dispose()
        {
        }
    }
}
