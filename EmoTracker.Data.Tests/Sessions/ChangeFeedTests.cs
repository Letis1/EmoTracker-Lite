#nullable enable
using System.Collections.Generic;
using System.Linq;
using EmoTracker.Data.Items;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Notes;
using EmoTracker.Data.Scripting;
using EmoTracker.Data.Sessions;
using Xunit;

namespace EmoTracker.Data.Tests.Sessions;

public class ChangeFeedTests
{
    static TrackerState PublishedState()
    {
        var state = new TrackerState("test");
        PackageInstance.Adopt(state, null, null);
        return state;
    }

    static List<ChangeBatch> Listen(TrackerState state)
    {
        var batches = new List<ChangeBatch>();
        state.Changed += batches.Add;
        return batches;
    }

    [Fact]
    public void Item_changes_on_a_published_state_reach_listeners_with_current_values()
    {
        TrackerState state = PublishedState();
        LuaItem item = state.Scripts.CreateLuaItem();
        List<ChangeBatch> batches = Listen(state);

        item.Name = "Sword";
        item.BadgeText = "3";

        ItemSnapshot latest = batches.SelectMany(b => b.Items).Last(s => ReferenceEquals(s.Item, item));
        Assert.Equal("Sword", latest.Name);
        Assert.Equal("3", latest.BadgeText);
    }

    [Fact]
    public void Section_changes_on_a_published_state_reach_listeners_with_current_values()
    {
        TrackerState state = PublishedState();
        var location = new Location(state) { Name = "Cave" };
        var section = new Section(location) { OwnerState = state };
        location.AddSection(section);
        List<ChangeBatch> batches = Listen(state);

        section.ChestCount = 3;
        section.AvailableChestCount = 2;

        SectionSnapshot latest = batches.SelectMany(b => b.Sections).Last(s => ReferenceEquals(s.Model, section));
        Assert.Equal(3u, latest.ChestCount);
        Assert.Equal(2u, latest.AvailableChestCount);
    }

    [Fact]
    public void Adding_a_note_changes_the_owning_location()
    {
        TrackerState state = PublishedState();
        var location = new Location(state) { Name = "Cave" };
        List<ChangeBatch> batches = Listen(state);

        location.NoteTakingSite.AddNote(new MarkdownTextWithItemsNote());

        LocationSnapshot latest = batches.SelectMany(b => b.Locations).Last(s => ReferenceEquals(s.Model, location));
        Assert.False(latest.NotesEmpty);
    }

    [Fact]
    public void A_state_that_is_still_loading_reports_objects_only_through_snapshots()
    {
        TrackerState state = new PackageInstance(null, null).State;
        List<ChangeBatch> batches = Listen(state);

        LuaItem item = state.Scripts.CreateLuaItem();
        item.Name = "Sword";

        Assert.Empty(batches);
        Assert.Equal("Sword", Assert.Single(state.SnapshotAll().Items).Name);
    }
}
