using EmoTracker.Data.Packages;
using System;
using NLua;

namespace EmoTracker.Data.AutoTracking;

public interface IUpdateWithConnector
{
    [LuaHide]
    void MarkDirty();

    [LuaHide]
    bool ShouldUpdate(DateTime now);

    [LuaHide]
    MemoryUpdateResult UpdateWithConnector(IAutoTrackingProvider provider, PackageManager.Game game);
}
