#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using EmoTracker.Core;
using EmoTracker.Data.Items;
using Xunit;

namespace EmoTracker.Data.Tests.Items;

/// <summary>
/// Documents the app's ground-truth item-type vocabulary (the tags
/// <see cref="JsonTypeTagsAttribute.CreateInstanceForTypeTag{T}"/> resolves at
/// runtime), so the DTO schema can be kept in lockstep and unknown-type
/// behavior is pinned down rather than assumed.
/// </summary>
public class ItemTypeRegistrationTests
{
    static HashSet<string> RegisteredTags()
    {
        _ = typeof(ItemBase); // ensure EmoTracker.Data is loaded for the scan
        var tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Type t in TypeRegistry<ItemBase>.SupportRegistry)
            foreach (var a in t.GetCustomAttributes(typeof(JsonTypeTagsAttribute), false).Cast<JsonTypeTagsAttribute>())
                foreach (var tag in a.TypeTags)
                    tags.Add(tag);
        return tags;
    }

    [Fact]
    public void App_registers_exactly_the_known_item_tags()
    {
        var expected = new[]
        {
            "toggle", "static", "consumable", "progressive", "progressive_toggle",
            "toggle_badged", "composite_toggle", "sectionchests", "blank", "lua",
        };
        Assert.Equal(expected.OrderBy(x => x), RegisteredTags().OrderBy(x => x));
    }

    [Fact]
    public void Progressive_badged_is_not_supported_and_resolves_to_null()
    {
        // pughud's "Ganon Crystals" aggregate uses this type; the app has no
        // class for it, so item creation returns null and the item is skipped
        // during pack load (ItemDatabase only adds non-null instances). Crystal
        // tracking on pughud comes from the supported per-dungeon
        // progressive_toggle items, not this one. A faithful migration must
        // reproduce this skip (no regression).
        Assert.DoesNotContain("progressive_badged", RegisteredTags());
        Assert.Null(JsonTypeTagsAttribute.CreateInstanceForTypeTag<ItemBase>("progressive_badged"));
    }
}