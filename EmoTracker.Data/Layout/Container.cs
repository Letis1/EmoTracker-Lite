using EmoTracker.Core;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace EmoTracker.Data.Layout
{
    public class Container : LayoutItem
    {
        protected ObservableCollection<LayoutItem> mItems = new ObservableCollection<LayoutItem>();

        public IEnumerable<LayoutItem> Items
        {
            get { return mItems; }
        }

        public override void Dispose()
        {
            DisposeCollection(mItems);
            mItems.Clear();

            base.Dispose();
        }

        internal void InitializePack(IEnumerable<LayoutItem> children)
        {
            mItems.Clear();
            foreach (LayoutItem child in children)
                mItems.Add(child);
        }

        public override IEnumerable<LayoutItem> EnumerateChildren()
        {
            foreach (var c in mItems) yield return c;
        }
    }
}
