#nullable enable
using System;

namespace EmoTracker.Data.AutoTracking;

// Pack scripts and memory watches read synchronously on the tracker thread.
public static class AutoTrackingDeviceReads
{
    public static bool Read(this IAutoTrackingDevice device, ulong startAddress, byte[] buffer)
    {
        (bool success, byte[]? data) = device.ReadAsync(startAddress, buffer.Length).GetAwaiter().GetResult();
        if (!success || data == null) { return false; }

        Buffer.BlockCopy(data, 0, buffer, 0, Math.Min(data.Length, buffer.Length));
        return true;
    }

    public static bool Read8(this IAutoTrackingDevice device, ulong address, out byte value)
    {
        byte[]? data = ReadExactly(device, address, 1);
        value = data?[0] ?? 0;
        return data != null;
    }

    public static bool Read16(this IAutoTrackingDevice device, ulong address, out ushort value)
    {
        byte[]? data = ReadExactly(device, address, 2);
        value = data != null ? BitConverter.ToUInt16(data, 0) : (ushort)0;
        return data != null;
    }

    static byte[]? ReadExactly(IAutoTrackingDevice device, ulong address, int length)
    {
        (bool success, byte[]? data) = device.ReadAsync(address, length).GetAwaiter().GetResult();
        return success && data != null && data.Length >= length ? data : null;
    }
}
