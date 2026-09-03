#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using EmoTracker.Core;
using EmoTracker.Data.Items;
using EmoTracker.Data.Layout;
using Xunit;

namespace EmoTracker.Data.Tests.Items;

/// <summary>
/// Documents the app's ground-truth item-type vocabulary (the tags
/// <see cref="JsonTypeTagsAttribute.CreateInstanceForTypeTag{T}"/> resolves at
/// runtime), so the DTO schema can be kept in lockstep and unknown-type
/// behavior is pinned down rather than assumed.
///
/// <para>
/// Production resolves tags from the explicit lists in
/// <c>JsonTypeRegistrations</c>. These tests reflect over the assembly to
/// assert those lists are complete, so a new tagged type that nobody
/// registered fails here rather than silently disappearing from packs.
/// </para>
/// </summary>
public class ItemTypeRegistrationTests
{
    static IReadOnlyList<Type> TaggedSubclassesOf<T>()
    {
        return typeof(ItemBase).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(T)) && !t.IsAbstract && !t.ContainsGenericParameters)
            .Where(t => t.GetCustomAttributes(typeof(JsonTypeTagsAttribute), false).Length > 0)
            .ToList();
    }

    static HashSet<string> RegisteredTags()
    {
        var tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Type t in TaggedSubclassesOf<ItemBase>())
            foreach (var a in t.GetCustomAttributes(typeof(JsonTypeTagsAttribute), false).Cast<JsonTypeTagsAttribute>())
                foreach (var tag in a.TypeTags)
                    tags.Add(tag);
        return tags;
    }

    static IEnumerable<Type> CreatableSubclassesOf<T>()
    {
        return TaggedSubclassesOf<T>()
            .Where(t => t.GetCustomAttributes(typeof(DisallowCreationFromTagAttribute), false).Length == 0);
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
    public void Every_tagged_item_type_is_registered()
    {
        var registered = JsonTypeTagsAttribute.RegisteredTypesFor<ItemBase>().Values.Distinct();
        Assert.Equal(
            CreatableSubclassesOf<ItemBase>().Select(t => t.Name).OrderBy(x => x),
            registered.Select(t => t.Name).OrderBy(x => x));
    }

    [Fact]
    public void Every_tagged_layout_type_is_registered()
    {
        var registered = JsonTypeTagsAttribute.RegisteredTypesFor<LayoutItem>().Values.Distinct();
        Assert.Equal(
            CreatableSubclassesOf<LayoutItem>().Select(t => t.Name).OrderBy(x => x),
            registered.Select(t => t.Name).OrderBy(x => x));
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
