using EmoTracker.Core;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace EmoTracker.Data.Layout
{
    public class DockPanel : LayoutItem
    {
        ObservableCollection<LayoutItem> mChildren = new ObservableCollection<LayoutItem>();

        public IEnumerable<LayoutItem> Children
        {
            get { return mChildren; }
        }

        public override void Dispose()
        {
            DisposeCollection(mChildren);
            mChildren.Clear();
            base.Dispose();
        }

        internal void InitializePack(IEnumerable<LayoutItem> children)
        {
            mChildren.Clear();
            foreach (LayoutItem child in children)
                mChildren.Add(child);
        }

        public override IEnumerable<LayoutItem> EnumerateChildren()
        {
            return mChildren;
        }
    }
}
