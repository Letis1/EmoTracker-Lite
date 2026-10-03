#nullable enable
using System.Linq;
using EmoTracker.Data.Items;
using Xunit;

namespace EmoTracker.Data.Tests.Items;

public class ItemTypeRegistrationTests
{
    // An item type without a tag cannot be written to a save file.
    [Fact]
    public void Every_item_type_has_a_save_tag()
    {
        var untagged = typeof(ItemBase).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(ItemBase)) && !t.IsAbstract && !t.ContainsGenericParameters)
            .Where(t => ItemTypeTags.DefaultTagFor(t) == null)
            .Select(t => t.Name);

        Assert.Empty(untagged);
    }
}
