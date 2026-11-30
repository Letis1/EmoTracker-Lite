using EmoTracker.Data.AutoTracking;
using EmoTracker.Data.Layout;
using EmoTracker.Data.Layout.Schema;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Notes;
using EmoTracker.Data.Sessions;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using LayoutModel = EmoTracker.Data.Layout.Layout;

namespace EmoTracker.Data.Tests.Sessions;

public sealed class ChangeFeedTests
{
    [Fact]
    public void Item_changes_on_a_published_state_reach_listeners_with_current_values()
    {
        var state = PublishedState();
        var item = state.Scripts.CreateLuaItem();
        var batches = Listen(state);

        item.Name = "Sword";
        item.BadgeText = "3";

        var latest = batches.SelectMany(b => b.Items).Last(s => ReferenceEquals(s.Item, item));
        Assert.Equal("Sword", latest.Name);
        Assert.Equal("3", latest.BadgeText);
    }

    [Fact]
    public void Section_changes_on_a_published_state_reach_listeners_with_current_values()
    {
        var state = PublishedState();
        var location = new Location(state) { Name = "Cave" };
        var section = new Section(location) { OwnerState = state };
        location.AddSection(section);
        var batches = Listen(state);

        section.ChestCount = 3;
        section.AvailableChestCount = 2;

        var latest = batches.SelectMany(b => b.Sections).Last(s => ReferenceEquals(s.Model, section));
        Assert.Equal(3u, latest.ChestCount);
        Assert.Equal(2u, latest.AvailableChestCount);
    }

    [Fact]
    public void Adding_a_note_changes_the_owning_location()
    {
        var state = PublishedState();
        var location = new Location(state) { Name = "Cave" };
        var batches = Listen(state);

        location.NoteTakingSite.AddNote(new MarkdownTextWithItemsNote());

        var latest = batches.SelectMany(b => b.Locations).Last(s => ReferenceEquals(s.Model, location));
        Assert.False(latest.NotesEmpty);
    }

    [Fact]
    public void Editing_a_note_on_a_published_state_reaches_listeners()
    {
        var state = PublishedState();
        var location = new Location(state) { Name = "Cave" };
        var note = new MarkdownTextWithItemsNote();
        location.NoteTakingSite.AddNote(note);
        var item = state.Scripts.CreateLuaItem();
        var batches = Listen(state);

        note.MarkdownSource = "Needs bombs";
        note.AddItem(item);

        var latest = batches.SelectMany(b => b.Notes).Last(s => ReferenceEquals(s.Model, note));
        Assert.Equal("Needs bombs", latest.MarkdownSource);
        Assert.Equal([item], latest.Items!);
    }

    [Fact]
    public void Auto_tracker_changes_on_a_published_state_reach_listeners()
    {
        var state = PublishedState();
        var batches = Listen(state);

        state.AutoTracker.ForceRefreshProperty(nameof(AutoTracker.Active));

        Assert.Contains(batches.SelectMany(b => b.AutoTrackers), s => ReferenceEquals(s.Model, state.AutoTracker));
    }

    [Fact]
    public void Script_output_and_clearing_reach_log_listeners()
    {
        var state = PublishedState();
        List<string> lines = [];
        var clears = 0;
        state.Scripts.LineLogged += line => lines.Add(line.Text);
        state.Scripts.LogCleared += () => clears++;

        state.Scripts.Output("first\nsecond");
        state.Scripts.ClearLogCommand.Execute(null);

        Assert.Equal(["first", "second"], lines);
        Assert.Equal(1, clears);
    }

    [Fact]
    public void Selecting_a_tab_on_a_published_state_reaches_listeners()
    {
        var state = PublishedState();
        var first = new TabPanel.Tab { OwnerState = state };
        var second = new TabPanel.Tab { OwnerState = state };
        var panel = new TabPanel { OwnerState = state };
        panel.InitializePack(HorizontalAlignment.Center, [first, second]);
        var batches = Listen(state);

        panel.CurrentTab = second;

        var latest = batches.SelectMany(b => b.LayoutItems).Last(s => ReferenceEquals(s.Model, panel));
        var details = Assert.IsType<TabPanelDetails>(latest.Details);
        Assert.Same(second, details.CurrentTab);
    }

    [Fact]
    public void A_layout_recorded_after_publishing_reports_every_element()
    {
        var state = PublishedState();
        var layout = new LayoutModel { OwnerState = state };
        layout.Load(
            LayoutSchema.ParseLayouts("""{ "t": { "type": "dock", "content": [{ "type": "text", "text": "x" }] } }""")
                ["t"],
            null
        );
        var batches = Listen(state);

        state.RecordLayout(layout);

        LayoutItemSnapshot[] elements = [.. batches.SelectMany(b => b.LayoutItems)];
        Assert.Contains(elements, s => s.Model is DockPanel);
        var text = Assert.IsType<TextDetails>(Assert.Single(elements, s => s.Model is TextBlock).Details);
        Assert.Equal("x", text.Text);
    }

    [Fact]
    public void Session_setting_changes_on_a_published_state_reach_listeners()
    {
        var state = PublishedState();
        var batches = Listen(state);

        state.Settings.DisplayAllLocations = true;

        var latest = batches.SelectMany(b => b.Settings).Last();
        Assert.True(latest.DisplayAllLocations);
    }

    [Fact]
    public void A_state_that_is_still_loading_reports_objects_only_through_snapshots()
    {
        var state = new PackageInstance(null, null).State;
        var batches = Listen(state);

        var item = state.Scripts.CreateLuaItem();
        item.Name = "Sword";

        Assert.Empty(batches);
        Assert.Equal("Sword", Assert.Single(state.SnapshotAll().Items).Name);
    }

    static TrackerState PublishedState()
    {
        var state = new TrackerState("test");
        PackageInstance.Adopt(state, null, null);
        return state;
    }

    static List<ChangeBatch> Listen(TrackerState state)
    {
        List<ChangeBatch> batches = [];
        state.Changed += batches.Add;
        return batches;
    }
}
