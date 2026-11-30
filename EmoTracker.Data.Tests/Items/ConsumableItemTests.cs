using EmoTracker.Data.Abstracts;
using EmoTracker.Data.Items;
using Newtonsoft.Json.Linq;
using Xunit;

namespace EmoTracker.Data.Tests.Items;

public sealed class ConsumableItemTests
{
    [Fact]
    public void A_saved_consumable_uses_its_saved_limits_before_restoring_counts()
    {
        var item = new ConsumableItem { MaxCount = 5 };
        var saved = JObject.Parse("""{"max_count":20,"min_count":2,"acquired_count":12,"consumed_count":3}""");

        Assert.True(((ITrackableItem)item).Load(saved));
        Assert.Equal(20, item.MaxCount);
        Assert.Equal(2, item.MinCount);
        Assert.Equal(12, item.AcquiredCount);
        Assert.Equal(3, item.ConsumedCount);
    }
}
