#nullable enable
using EmoTracker.Data.AutoTracking;
using Xunit;

namespace EmoTracker.Data.Tests.AutoTracking;

public sealed class LuaMemorySegmentTests
{
    // Many pack callbacks return nothing. Treating that as a failure reran them on every poll, and each run
    // overwrote chests the user had just marked.
    [Fact]
    public void A_callback_that_returns_nothing_has_handled_the_segment()
    {
        Assert.True(LuaMemorySegment.IsHandled(null!));
        Assert.True(LuaMemorySegment.IsHandled([]));
    }

    [Fact]
    public void A_callback_that_returns_false_or_nil_runs_again()
    {
        Assert.False(LuaMemorySegment.IsHandled([false]));
        Assert.False(LuaMemorySegment.IsHandled([null!]));
    }

    [Fact]
    public void Any_other_value_counts_as_handled_like_a_Lua_condition()
    {
        Assert.True(LuaMemorySegment.IsHandled([true]));
        Assert.True(LuaMemorySegment.IsHandled([0.0]));
        Assert.True(LuaMemorySegment.IsHandled([""]));
    }
}
