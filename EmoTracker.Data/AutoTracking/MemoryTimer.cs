using EmoTracker.Data.Packages;
using System;
using NLua;

namespace EmoTracker.Data.AutoTracking;

public class MemoryTimer(string name, Func<IAutoTrackingProvider, PackageManager.Game, bool> callback, int period = 500)
    : IUpdateWithConnector, IDisposable
{
    readonly Func<IAutoTrackingProvider, PackageManager.Game, bool> _callback = callback;
    DateTime _lastUpdate;

    public string Name { get; } = name;
    public int Period { get; } = period;

    [LuaHide]
    public bool ShouldUpdate(DateTime now)
    {
        lock (this)
        {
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
        try
        {
            lock (this)
            {
                _lastUpdate = DateTime.Now;
            }

            if (_callback != null)
            {
                return _callback(provider, game) ? MemoryUpdateResult.Success : MemoryUpdateResult.Error;
            }
        }
        catch
        {
        }

        return MemoryUpdateResult.Error;
    }

    public void MarkDirty()
    {
    }

    public void Dispose()
    {
    }
}
