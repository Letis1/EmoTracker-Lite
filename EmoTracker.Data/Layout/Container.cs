using System.Collections.Generic;

namespace EmoTracker.Data.Layout
{
    public class Container : LayoutPanel
    {
        // Pack scripts read a container's children as Items.
        public IEnumerable<LayoutItem> Items => Children;
    }
}
