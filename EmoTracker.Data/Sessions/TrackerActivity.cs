#nullable enable
using System;

namespace EmoTracker.Data.Sessions;

// What the tracker is doing right now. The UI reads it from another thread to explain a wait.
public sealed class TrackerActivity
{
    volatile string? _current;

    public string? Current => _current;

    public Scope Begin(string description)
    {
        var scope = new Scope(this, _current);
        _current = description;
        return scope;
    }

    public readonly struct Scope(TrackerActivity activity, string? previous) : IDisposable
    {
        public void Dispose()
        {
            activity._current = previous;
        }
    }
}
