#nullable enable
using System.Collections.Generic;
using System.Linq;
using EmoTracker.Data.Items;
using EmoTracker.Data.Scripting;
using EmoTracker.Data.Sessions;
using Xunit;

namespace EmoTracker.Data.Tests.Sessions;

public class ItemChangeFeedTests
{
    [Fact]
    public void Item_changes_on_a_published_state_reach_listeners_with_current_values()
    {
        var state = new TrackerState("test");
        PackageInstance.Adopt(state, null, null);
        LuaItem item = state.Scripts.CreateLuaItem();

        var batches = new List<IReadOnlyList<ItemSnapshot>>();
        state.ItemsChanged += batches.Add;

        item.Name = "Sword";
        item.BadgeText = "3";

        ItemSnapshot latest = batches.SelectMany(b => b).Last(s => ReferenceEquals(s.Item, item));
        Assert.Equal("Sword", latest.Name);
        Assert.Equal("3", latest.BadgeText);
    }

    [Fact]
    public void A_state_that_is_still_loading_reports_items_only_through_snapshots()
    {
        TrackerState state = new PackageInstance(null, null).State;

        var batches = new List<IReadOnlyList<ItemSnapshot>>();
        state.ItemsChanged += batches.Add;

        LuaItem item = state.Scripts.CreateLuaItem();
        item.Name = "Sword";

        Assert.Empty(batches);
        Assert.Equal("Sword", Assert.Single(state.SnapshotItems()).Name);
    }
}
