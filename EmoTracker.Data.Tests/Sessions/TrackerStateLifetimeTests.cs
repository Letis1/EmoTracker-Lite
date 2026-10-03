#nullable enable
using System;
using System.Runtime.CompilerServices;
using EmoTracker.Data.Sessions;
using Xunit;

namespace EmoTracker.Data.Tests.Sessions;

public sealed class TrackerStateLifetimeTests
{
    // Every reset and pack load replaces the tracker state, so anything static that holds on to a closed one
    // keeps a whole tracker in memory for the rest of the session.
    [Fact]
    public void A_closed_tracker_state_can_be_collected()
    {
        WeakReference closed = CreateAndClose();

        for (int i = 0; i < 3 && closed.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.False(closed.IsAlive);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference CreateAndClose()
    {
        TrackerState state = new TrackerState("test");
        WeakReference reference = new WeakReference(state);
        state.Dispose();
        return reference;
    }
}
