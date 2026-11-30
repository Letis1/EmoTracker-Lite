using EmoTracker.Data.Notes;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Sessions;
using System;
using System.IO;
using System.Linq;
using Xunit;

namespace EmoTracker.Data.Tests.Sessions;

public sealed class PackLoadErrorTests : IDisposable
{
    // Resetting the locations builds pack:// image references, a scheme the app registers at startup.
    static PackLoadErrorTests()
    {
        if (!UriParser.IsKnownScheme("pack"))
        {
            UriParser.Register(new GenericUriParser(GenericUriParserOptions.GenericAuthority), "pack", -1);
        }
    }

    readonly string _root = Path.Combine(Path.GetTempPath(), $"emotracker-loaderrors-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_root)) { Directory.Delete(_root, true); }
    }

    GamePack CreatePack()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(
            Path.Combine(_root, "manifest.json"),
            """{"package_uid":"test","package_version":"1.0","name":"Test"}""");
        var package = GamePack.TryLoad(new PackDirectory(_root));
        Assert.NotNull(package);
        return package;
    }

    int LoadPackWithItems(string itemsJson)
    {
        var package = CreatePack();
        File.WriteAllText(Path.Combine(_root, "items.json"), itemsJson);

        var state = new TrackerState("test");
        using var instance = PackageInstance.Adopt(state, package, null);
        PackageLoader.LoadCandidateInto(state, package, null, null);
        return state.Scripts.ErrorCount;
    }

    [Fact]
    public void Note_capture_uses_the_nearest_location_override_or_the_pack_default()
    {
        var package = CreatePack();
        File.WriteAllText(Path.Combine(_root, "settings.json"),
            """{"capture_item_layout_default":"pack_capture"}""");
        File.WriteAllText(Path.Combine(_root, "locations.json"),
            """
            [
              { "name": "World", "capture_item_layout": "world_capture", "children": [
                { "name": "Cave", "capture_item_layout": " " },
                { "name": "Tower", "capture_item_layout": "tower_capture" }
              ] }
            ]
            """);

        var state = new TrackerState("test");
        using var instance = PackageInstance.Adopt(state, package, null);
        PackageLoader.LoadCandidateInto(state, package, null, null);
        var world = Assert.Single(state.Locations.Root.Children);
        var cave = world.Children.Single(location => location.Name == "Cave");
        var tower = world.Children.Single(location => location.Name == "Tower");

        var note = new MarkdownTextWithItemsNote();
        Assert.Equal("tracker_capture_item", note.ItemCaptureLayout);
        Assert.True(state.NoteTakingSite.AddNote(note));
        Assert.Equal("pack_capture", NoteSnapshot.Of(note).ItemCaptureLayout);
        Assert.True(state.NoteTakingSite.RemoveNote(note));

        Assert.True(cave.NoteTakingSite.AddNote(note));
        Assert.Equal("world_capture", NoteSnapshot.Of(note).ItemCaptureLayout);
        cave.NoteTakingSite.Clear();
        Assert.Equal("tracker_capture_item", note.ItemCaptureLayout);

        Assert.True(tower.NoteTakingSite.AddNote(note));
        Assert.Equal("tower_capture", NoteSnapshot.Of(note).ItemCaptureLayout);
    }

    [Fact]
    public void A_file_that_fails_to_load_is_counted()
    {
        Assert.Equal(1, LoadPackWithItems("[ { \"type\": "));
    }

    [Fact]
    public void A_clean_load_counts_no_errors()
    {
        Assert.Equal(0, LoadPackWithItems("[]"));
    }
}
