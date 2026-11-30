using EmoTracker.Data.Packages;
using EmoTracker.Data.Scripting;
using System;
using NLua;

namespace EmoTracker.Data.AutoTracking;

public abstract class MemorySegment : ModelTypeBase, IMemorySegment, IUpdateWithConnector, IDisposable
{
    #region -- Global Event Hooks --

    public delegate void MemorySegmentUpdatedHandler(MemorySegment segment, IAutoTrackingProvider provider,
        PackageManager.Game game);

    public static event MemorySegmentUpdatedHandler OnMemorySegmentModified;

    public static event MemorySegmentUpdatedHandler OnMemorySegmentUpdated;

    #endregion

    DateTime _lastUpdate;
    bool _dirty;
    readonly byte[][] _buffers;

    public string Name { get; }
    public int Period { get; } = 500;
    public ulong StartAddress { get; }
    public ulong EndAddress => StartAddress + (Length - 1);
    public ulong Length { get; }

    public bool Dirty
    {
        get
        {
            lock (this) { return _dirty; }
        }
        set
        {
            lock (this) { _dirty = value; }
        }
    }

    public bool Frozen { get; protected set; }

    byte[] ReadBuffer => _buffers[0];
    byte[] WriteBuffer => _buffers[1];

    public bool ContainsAddress(ulong address)
    {
        if (address >= StartAddress)
        {
            var offset = address - StartAddress;
            if (offset < Length) { return true; }
        }

        return false;
    }

    ulong GetOffsetForAddress(ulong address)
    {
        if (address >= StartAddress)
        {
            var offset = address - StartAddress;
            if (offset < Length) { return offset; }
        }

        throw new InvalidOperationException("Address is not contained within this segment");
    }

    public byte ReadUInt8(ulong address, bool rawRead = false)
    {
        if (ReadBuffer != null)
        {
            try
            {
                var offset = GetOffsetForAddress(address);
                return ReadBuffer[offset];
            }
            catch
            {
                var scripts = OwnerState?.Scripts;
                scripts?.OutputError("Address 0x{0:x} is out of range of segment '{3}' = [0x{1:x}:0x{2:x}]",
                    address, StartAddress, StartAddress + Length, Name);
            }
        }

        return 0;
    }

    public sbyte ReadInt8(ulong address, bool rawRead = false)
    {
        return unchecked((sbyte)ReadUInt8(address));
    }

    public ushort ReadUInt16(ulong address, bool rawRead = false)
    {
        if (ReadBuffer != null)
        {
            try
            {
                GetOffsetForAddress(address);

                var b0 = ReadUInt8(address);
                var b1 = ReadUInt8(address + 1);

                var value = (ushort)((uint)b1 << 8 | b0);
                return value;
            }
            catch
            {
                var scripts = OwnerState?.Scripts;
                scripts?.OutputError("Address 0x{0:x} is out of range of segment '{3}' = [0x{1:x}:0x{2:x}]",
                    address, StartAddress, StartAddress + Length, Name);
            }
        }

        return 0;
    }

    public short ReadInt16(ulong address, bool rawRead = false)
    {
        return 0;
    }

    public MemorySegment(string name, ulong startAddress, ulong length, int period = 500)
    {
        if (length == 0) { throw new InvalidOperationException("Buffer must have non-zero size"); }

        Name = name;
        _dirty = true;
        StartAddress = startAddress;
        Length = length;
        Period = period;
        _buffers = new byte[2][];
        _buffers[0] = new byte[length];
        _buffers[1] = new byte[length];
    }

    public void Freeze()
    {
        Frozen = true;
    }

    public void Unfreeze()
    {
        Frozen = false;
    }

    public void MarkDirty()
    {
        Dirty = true;
    }

    [LuaHide]
    public bool ShouldUpdate(DateTime now)
    {
        lock (this)
        {
            if (Frozen) { return false; }

            if (Dirty) { return true; }

            if (_lastUpdate.ToBinary() != 0)
            {
                if ((now - _lastUpdate).CompareTo(TimeSpan.FromMilliseconds(Period)) < 0) { return false; }
            }

            return true;
        }
    }

    [LuaHide]
    public MemoryUpdateResult UpdateWithConnector(IAutoTrackingProvider provider, PackageManager.Game game)
    {
        if (Frozen) { return MemoryUpdateResult.Success; }

        try
        {
            var readResult = false;
            {
                var attempts = 0;
                while (attempts < 5 && !readResult)
                {
                    try
                    {
                        readResult = provider.DefaultDevice?.Read(StartAddress, WriteBuffer) == true;
                    }
                    catch { }

                    ++attempts;
                }
            }

            if (readResult)
            {
                var modified = Dirty;
                for (ulong i = 0; !modified && i < Length; ++i)
                {
                    if (ReadBuffer[i] != WriteBuffer[i])
                    {
                        modified = true;
                        break;
                    }
                }

                if (modified)
                {
                    lock (this)
                    {
                        Buffer.BlockCopy(WriteBuffer, 0, ReadBuffer, 0, (int)Length);

                        OnMemorySegmentModified?.Invoke(this, provider, game);

                        OnSegmentDataUpdated();
                    }
                }

                OnMemorySegmentUpdated?.Invoke(this, provider, game);

                _lastUpdate = DateTime.Now;

                return MemoryUpdateResult.Success;
            }
        }
        catch
        {
        }

        return MemoryUpdateResult.Error;
    }

    protected abstract void OnSegmentDataUpdated();

    public override void Dispose()
    {
        base.Dispose();
    }
}
