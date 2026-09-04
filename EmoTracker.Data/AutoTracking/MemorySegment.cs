using EmoTracker.Core.DataModel;
using EmoTracker.Core.Services;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Scripting;
using NLua;
using System;

namespace EmoTracker.Data.AutoTracking
{
    public abstract class MemorySegment : ModelTypeBase, IMemorySegment, IUpdateWithConnector, IDisposable
    {
        #region -- Global Event Hooks --

        public delegate void MemorySegmentUpdatedHandler(MemorySegment segment, IAutoTrackingProvider provider, PackageManager.Game game);

        public static event MemorySegmentUpdatedHandler OnMemorySegmentModified;

        public static event MemorySegmentUpdatedHandler OnMemorySegmentUpdated;

        #endregion

        string mName;
        ulong mStartAddress;
        ulong mLength;
        int mPeriod = 500;

        DateTime mLastUpdate;
        bool mbDirty;
        bool mbFrozen;
        byte[][] mBuffers;

        public string Name => mName;
        public int Period => mPeriod;
        public ulong StartAddress => mStartAddress;
        public ulong EndAddress => mStartAddress + (Length - 1);
        public ulong Length => mLength;

        public bool Dirty
        {
            get { lock (this) { return mbDirty; } }
            set { lock (this) { mbDirty = value; } }
        }

        public bool Frozen
        {
            get { return mbFrozen; }
            protected set { mbFrozen = value; }
        }

        byte[] ReadBuffer => mBuffers[0];
        byte[] WriteBuffer => mBuffers[1];

        public bool ContainsAddress(ulong address)
        {
            if (address >= mStartAddress)
            {
                ulong offset = address - mStartAddress;
                if (offset < mLength)
                    return true;
            }

            return false;
        }

        ulong GetOffsetForAddress(ulong address)
        {
            if (address >= mStartAddress)
            {
                ulong offset = address - mStartAddress;
                if (offset < mLength)
                    return offset;
            }

            throw new InvalidOperationException("Address is not contained within this segment");
        }

        public byte ReadUInt8(ulong address, bool bRawRead = false)
        {
            if (ReadBuffer != null)
            {
                try
                {
                    ulong offset = GetOffsetForAddress(address);
                    return ReadBuffer[offset];
                }
                catch
                {
                    var scripts = (this.OwnerState as Sessions.TrackerState)?.Scripts;
                    scripts?.OutputError("Address 0x{0:x} is out of range of segment '{3}' = [0x{1:x}:0x{2:x}]",
                        address, StartAddress, StartAddress + Length, Name);
                }
            }

            return 0;
        }

        public sbyte ReadInt8(ulong address, bool bRawRead = false)
        {
            return unchecked((sbyte)ReadUInt8(address));
        }

        public ushort ReadUInt16(ulong address, bool bRawRead = false)
        {
            if (ReadBuffer != null)
            {
                try
                {
                    GetOffsetForAddress(address);

                    byte b0 = ReadUInt8(address);
                    byte b1 = ReadUInt8(address + 1);

                    ushort value = (ushort)((uint)b1 << 8 | b0);
                    return value;
                }
                catch
                {
                    var scripts = (this.OwnerState as Sessions.TrackerState)?.Scripts;
                    scripts?.OutputError("Address 0x{0:x} is out of range of segment '{3}' = [0x{1:x}:0x{2:x}]",
                        address, StartAddress, StartAddress + Length, Name);
                }
            }

            return 0;
        }

        public short ReadInt16(ulong address, bool bRawRead = false)
        {
            return 0;
        }

        public MemorySegment(string name, ulong startAddress, ulong length, int period = 500)
        {
            if (length == 0)
                throw new InvalidOperationException("Buffer must have non-zero size");

            mName = name;
            mbDirty = true;
            mStartAddress = startAddress;
            mLength = length;
            mPeriod = period;
            mBuffers = new byte[2][];
            mBuffers[0] = new byte[length];
            mBuffers[1] = new byte[length];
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
                if (Frozen)
                    return false;

                if (Dirty)
                    return true;

                if (mLastUpdate.ToBinary() != 0)
                {
                    if ((now - mLastUpdate).CompareTo(TimeSpan.FromMilliseconds(Period)) < 0)
                        return false;
                }

                return true;
            }
        }

        [LuaHide]
        public MemoryUpdateResult UpdateWithConnector(IAutoTrackingProvider provider, PackageManager.Game game)
        {
            if (Frozen)
                return MemoryUpdateResult.Success;

            try
            {
                bool bReadResult = false;
                {
                    int attempts = 0;
                    while (attempts < 5 && !bReadResult)
                    {
                        try
                        {
                            bReadResult = provider.Read(StartAddress, WriteBuffer);
                        }
                        catch { }

                        ++attempts;
                    }
                }

                if (bReadResult)
                {
                    bool bModified = Dirty;
                    for (ulong i = 0; !bModified && i < Length; ++i)
                    {
                        if (ReadBuffer[i] != WriteBuffer[i])
                        {
                            bModified = true;
                            break;
                        }
                    }

                    if (bModified)
                    {
                        lock (this)
                        {
                            Buffer.BlockCopy(WriteBuffer, 0, ReadBuffer, 0, (int)Length);

                            OnMemorySegmentModified?.Invoke(this, provider, game);

                            OnSegmentDataUpdated();
                        }
                    }

                    OnMemorySegmentUpdated?.Invoke(this, provider, game);

                    mLastUpdate = DateTime.Now;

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
}
