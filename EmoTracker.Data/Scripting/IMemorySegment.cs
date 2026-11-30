namespace EmoTracker.Data.Scripting;

public interface IMemorySegment
{
    string Name { get; }
    ulong StartAddress { get; }

    ulong Length { get; }

    byte ReadUInt8(ulong address, bool rawRead = false);

    sbyte ReadInt8(ulong address, bool rawRead = false);

    ushort ReadUInt16(ulong address, bool rawRead = false);

    short ReadInt16(ulong address, bool rawRead = false);

    void Freeze();
    void Unfreeze();
}
