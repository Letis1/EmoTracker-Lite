#nullable enable
using System.Collections.Generic;
using EmoTracker.Data.AutoTracking;
using EmoTracker.Data.Sessions;
using Xunit;

namespace EmoTracker.Data.Tests.AutoTracking;

// The auto tracker walks the watches on its poll thread while pack scripts add and remove them.
public sealed class MemoryWatchListTests
{
    [Fact]
    public void Changing_the_memory_watches_does_not_disturb_a_poll_walking_them()
    {
        using TrackerState state = new TrackerState("test");
        LuaMemorySegment first = state.Scripts.AddMemoryWatch("first", 0, 1, callback: null!);
        using IEnumerator<LuaMemorySegment> poll = state.Scripts.MemorySegments.GetEnumerator();
        Assert.True(poll.MoveNext());

        LuaMemorySegment second = state.Scripts.AddMemoryWatch("second", 0, 1, callback: null!);
        state.Scripts.RemoveMemoryWatch(first);

        Assert.False(poll.MoveNext());
        Assert.Same(second, Assert.Single(state.Scripts.MemorySegments));
    }

    [Fact]
    public void Changing_the_memory_timers_does_not_disturb_a_poll_walking_them()
    {
        using TrackerState state = new TrackerState("test");
        MemoryTimer first = state.Scripts.AddMemoryTimer("first", (_, _) => true);
        using IEnumerator<MemoryTimer> poll = state.Scripts.MemoryTimers.GetEnumerator();
        Assert.True(poll.MoveNext());

        MemoryTimer second = state.Scripts.AddMemoryTimer("second", (_, _) => true);
        state.Scripts.RemoveMemoryTimer(first);

        Assert.False(poll.MoveNext());
        Assert.Same(second, Assert.Single(state.Scripts.MemoryTimers));
    }
}
