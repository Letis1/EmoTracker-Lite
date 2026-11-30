using System.Collections.Generic;

namespace EmoTracker.Data.Abstracts;

public interface IItemCollection
{
    IEnumerable<ITrackableItem> Items { get; }

    bool AddItem(ITrackableItem item);
    bool RemoveItem(ITrackableItem item);
}
