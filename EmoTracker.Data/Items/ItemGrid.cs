using EmoTracker.Core;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace EmoTracker.Data.Items
{
    public class ItemList : ObservableCollection<ITrackableItem>
    {
    };

    public class ItemGrid : ObservableObject
    {
        readonly ObservableCollection<ItemList> mRows = new ObservableCollection<ItemList>();

        public IEnumerable<ItemList> Rows => mRows;

        string mLegacyMargin;
        public string LegacyMargin
        {
            get { return mLegacyMargin; }
            set { SetProperty(ref mLegacyMargin, value); }
        }

        double mItemWidth = 32;
        public double ItemWidth
        {
            get { return mItemWidth; }
            set { SetProperty(ref mItemWidth, value); }
        }

        double mItemHeight = 32;
        public double ItemHeight
        {
            get { return mItemHeight; }
            set { SetProperty(ref mItemHeight, value); }
        }

        string mItemMargin;
        public string ItemMargin
        {
            get { return mItemMargin; }
            set { SetProperty(ref mItemMargin, value); }
        }

        double mBadgeFontSize = 12;
        public double BadgeFontSize
        {
            get { return mBadgeFontSize; }
            set { SetProperty(ref mBadgeFontSize, value); }
        }

        public void Clear()
        {
            mRows.Clear();
        }

        internal void InitializePack(string itemMargin, double itemWidth, double itemHeight, double badgeFontSize, IEnumerable<IEnumerable<ITrackableItem>> rows)
        {
            ItemMargin = itemMargin;
            ItemWidth = itemWidth;
            ItemHeight = itemHeight;
            BadgeFontSize = badgeFontSize;

            mRows.Clear();
            foreach (var row in rows)
            {
                var resolved = new ItemList();
                foreach (ITrackableItem item in row)
                    resolved.Add(item);

                mRows.Add(resolved);
            }
        }
    }
}
