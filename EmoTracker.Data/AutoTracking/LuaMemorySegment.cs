using EmoTracker.Core.Services;
using System;
using NLua;

namespace EmoTracker.Data.AutoTracking;

public class LuaMemorySegment(
    string name,
    ulong startAddress,
    ulong length,
    int period = 500) : MemorySegment(name, startAddress, length, period)
{
    public LuaFunction Callback { get; set; }

    protected override void OnSegmentDataUpdated()
    {
        var state = OwnerState;
        if (state == null) { return; }

        var scripts = state.Scripts;
        if (scripts == null) { return; }

        if (Callback == null) { return; }

        TrackerDispatch.Post(() =>
        {
            try
            {
                var liveCallback = Callback;
                if (liveCallback == null) { return; }

                if (!scripts.IsLuaLoaded) { return; }

                object[] result;
                using (new LocationDatabase.SuspendRefreshScope(state.Locations))
                {
                    result = scripts.SafeCall(liveCallback, this);
                }

                if (IsHandled(result))
                {
                    Dirty = false;
                }
            }
            catch (Exception ex)
            {
                scripts.OutputException(ex);
                Dirty = false;
            }
        });
    }

    // A segment stays dirty only when its callback returns false or nil. Callbacks that return nothing would
    // otherwise run on every poll and overwrite changes the user made since memory last changed.
    internal static bool IsHandled(object[] result)
    {
        return result == null || result.Length == 0 || result[0] is not (null or false);
    }

    public override void Dispose()
    {
        try { Callback?.Dispose(); }
        catch { }

        Callback = null;
        base.Dispose();
    }
}
