#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using EmoTracker.Data.Items;
using EmoTracker.Data.Layout;
using EmoTracker.Data.Scripting;
using Xunit;

namespace EmoTracker.Data.Tests.Items;

/// <summary>
/// Documents the app's ground-truth item-type vocabulary (the tags
/// <see cref="ItemTypeTags.Create"/> resolves at runtime), so the DTO schema
/// can be kept in lockstep and unknown-type behavior is pinned down rather
/// than assumed.
///
/// <para>
/// Production resolves tags from the explicit tables in
/// <see cref="ItemTypeTags"/> and <see cref="LayoutTypeTags"/>. These tests
/// reflect over the assembly to assert the tables are complete, so a new
/// concrete type that nobody listed fails here rather than silently
/// disappearing from packs.
/// </para>
/// </summary>
public class ItemTypeRegistrationTests
{
    static IReadOnlyList<Type> ConcreteSubclassesOf<T>()
    {
        return typeof(ItemBase).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(T)) && !t.IsAbstract && !t.ContainsGenericParameters)
            .ToList();
    }

    [Fact]
    public void App_registers_exactly_the_known_item_tags()
    {
        var expected = new[]
        {
            "toggle", "static", "consumable", "progressive", "progressive_toggle",
            "toggle_badged", "composite_toggle", "sectionchests", "blank", "lua",
        };
        Assert.Equal(expected.OrderBy(x => x), ItemTypeTags.AllTags.OrderBy(x => x));
    }

    [Fact]
    public void Every_item_type_is_listed()
    {
        Assert.Equal(
            ConcreteSubclassesOf<ItemBase>().Select(t => t.Name).OrderBy(x => x),
            ItemTypeTags.AllTypes.Select(t => t.Name).OrderBy(x => x));
    }

    [Fact]
    public void Every_layout_type_is_listed()
    {
        Assert.Equal(
            ConcreteSubclassesOf<LayoutItem>().Select(t => t.Name).OrderBy(x => x),
            LayoutTypeTags.AllTypes.Select(t => t.Name).OrderBy(x => x));
    }

    [Fact]
    public void Lua_items_carry_a_tag_but_cannot_be_created_from_one()
    {
        // ScriptManager builds LuaItem. The tag exists only so a save
        // reference can name the type.
        Assert.Null(ItemTypeTags.Create("lua"));
        Assert.Equal("lua", ItemTypeTags.DefaultTagFor(typeof(LuaItem)));
    }

    [Fact]
    public void Container_and_recent_pins_keep_their_legacy_aliases()
    {
        Assert.IsType<Container>(LayoutTypeTags.Create("grid", null));
        Assert.IsType<RecentPinnedLocations>(LayoutTypeTags.Create("recent_pins", null));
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
        Assert.DoesNotContain("progressive_badged", ItemTypeTags.AllTags);
        Assert.Null(ItemTypeTags.Create("progressive_badged"));
    }
}
