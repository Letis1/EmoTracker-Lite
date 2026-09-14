#nullable enable
using System;
using System.IO;
using System.Linq;
using EmoTracker.Data.Items;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Notes;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Sessions;
using Newtonsoft.Json.Linq;
using Xunit;

namespace EmoTracker.Data.Tests.Sessions;

public class SaveRoundTripTests : IDisposable
{
    readonly string _root = Path.Combine(Path.GetTempPath(), $"emotracker-roundtrip-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_root)) { Directory.Delete(_root, true); }
    }

    static readonly byte[] OnePixelPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    const string ItemsJson = """
                             [
                               { "name": "Sword", "type": "toggle", "codes": "sword", "img": "sword.png" },
                               { "name": "Shield", "type": "toggle", "codes": "shield", "img": "shield.png" }
                             ]
                             """;

    const string LocationsJson = """
                                 [
                                   {
                                     "name": "World",
                                     "children": [
                                       {
                                         "name": "Cave",
                                         "sections": [
                                           { "name": "Chests", "item_count": 3 }
                                         ]
                                       },
                                       {
                                         "name": "Tower",
                                         "sections": [
                                           { "name": "Upper", "item_count": 2 },
                                           { "name": "Lower", "item_count": 1 }
                                         ]
                                       }
                                     ]
                                   }
                                 ]
                                 """;

    GamePack BuildPack()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(
            Path.Combine(_root, "manifest.json"),
            """{"package_uid":"test","package_version":"1.0","name":"Test"}""");
        File.WriteAllText(Path.Combine(_root, "items.json"), ItemsJson);
        File.WriteAllText(Path.Combine(_root, "locations.json"), LocationsJson);
        File.WriteAllBytes(Path.Combine(_root, "sword.png"), OnePixelPng);
        File.WriteAllBytes(Path.Combine(_root, "shield.png"), OnePixelPng);

        GamePack? pack = GamePack.TryLoad(new PackDirectory(_root));
        Assert.NotNull(pack);
        return pack;
    }

    static TrackerState LoadState(GamePack pack, out PackageInstance instance)
    {
        var state = new TrackerState("test");
        instance = PackageInstance.Adopt(state, pack, null);
        Assert.True(state.Items.IncrementalLoad("items.json", pack, state: state));
        Assert.True(state.Locations.IncrementalLoad("locations.json", pack, state: state));
        return state;
    }

    static Section FindSection(TrackerState state, string location, string section)
    {
        Location? match = state.Locations.VisibleLocations
            .FirstOrDefault(l => string.Equals(l.Name, location, StringComparison.Ordinal));
        Assert.NotNull(match);
        Section? found = match.FindSection(section);
        Assert.NotNull(found);
        return found;
    }

    static ToggleItem FindItem(TrackerState state, string name)
    {
        return state.Items.Items.OfType<ToggleItem>()
            .First(i => string.Equals(i.Name, name, StringComparison.Ordinal));
    }

    // Restoring a save into a state loaded from the same pack has to reproduce every value
    // the save records. A restore that refuses has already reset the tracker it was
    // restoring into, so returning false is a wipe, not a no-op.
    [Fact]
    public void Saved_progress_restores_into_a_freshly_loaded_state()
    {
        GamePack pack = BuildPack();

        TrackerState saved = LoadState(pack, out PackageInstance savedInstance);
        using (savedInstance)
        {
            FindItem(saved, "Sword").Active = true;
            FindSection(saved, "Cave", "Chests").AvailableChestCount = 1;
            FindSection(saved, "Tower", "Upper").AvailableChestCount = 0;

            Location tower = saved.Locations.VisibleLocations
                .First(l => string.Equals(l.Name, "Tower", StringComparison.Ordinal));
            tower.Pinned = true;
            tower.ModifiedByUser = true;

            var note = new MarkdownTextWithItemsNote { MarkdownSource = "Check the tower" };
            note.AddItem(FindItem(saved, "Sword"));
            saved.NoteTakingSite.AddNote(note);

            JObject root = saved.SaveProgressToJObject();
            Assert.NotNull(root);

            TrackerState restored = LoadState(pack, out PackageInstance restoredInstance);
            using (restoredInstance)
            {
                Assert.True(restored.LoadProgressFromJObject(root));

                Assert.True(FindItem(restored, "Sword").Active);
                Assert.False(FindItem(restored, "Shield").Active);

                Assert.Equal(1u, FindSection(restored, "Cave", "Chests").AvailableChestCount);
                Assert.Equal(0u, FindSection(restored, "Tower", "Upper").AvailableChestCount);
                Assert.Equal(1u, FindSection(restored, "Tower", "Lower").AvailableChestCount);

                Location restoredTower = restored.Locations.VisibleLocations
                    .First(l => string.Equals(l.Name, "Tower", StringComparison.Ordinal));
                Assert.True(restoredTower.Pinned);
                Assert.True(restoredTower.ModifiedByUser);

                MarkdownTextWithItemsNote restoredNote = Assert.IsType<MarkdownTextWithItemsNote>(
                    Assert.Single(restored.NoteTakingSite.Notes));
                Assert.Equal("Check the tower", restoredNote.MarkdownSource);
                Assert.Same(FindItem(restored, "Sword"), Assert.Single(restoredNote.Items));
            }
        }
    }
}
