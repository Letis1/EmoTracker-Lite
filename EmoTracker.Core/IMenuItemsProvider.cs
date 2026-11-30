using System.Collections.Generic;

namespace EmoTracker.Core;

public interface IMenuItemsProvider
{
    IEnumerable<object> Items { get; }
}
