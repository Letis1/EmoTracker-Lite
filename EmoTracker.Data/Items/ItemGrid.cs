using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Data.Core.DataModel;
using EmoTracker.Data.JSON;
using Newtonsoft.Json.Linq;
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
        readonly List<List<ModelReference<ITrackableItem>>> mRowRefs = new List<List<ModelReference<ITrackableItem>>>();

        public IEnumerable<ItemList> Rows => mRows;

        readonly List<List<string>> mRowCodes = new List<List<string>>();
        internal IReadOnlyList<IReadOnlyList<string>> RowCodes => mRowCodes;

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
            mRowRefs.Clear();
            mRowCodes.Clear();
        }

        public void Load(JObject data, ModelTypeBase holder)
        {
            ItemMargin = data.GetValue<string>("item_margin", "5");
            ItemWidth = mItemHeight = data.GetValue<double>("item_size", 32.0f);
            ItemWidth = data.GetValue<double>("item_width", ItemWidth);
            ItemHeight = data.GetValue<double>("item_height", ItemHeight);
            BadgeFontSize = data.GetValue<double>("badge_font_size", 12.0);
            LoadRows(data.GetValue<JArray>("rows"), holder);
        }

        void LoadRows(JArray data, ModelTypeBase holder)
        {
            mRowCodes.Clear();
            mRowRefs.Clear();
            mRows.Clear();
            if (data == null) return;

            var itemDb = (holder?.OwnerState as Sessions.TrackerState)?.Items;

            foreach (JArray rowData in data)
            {
                var rowCodes = new List<string>(rowData.Count);
                var rowRefs = new List<ModelReference<ITrackableItem>>(rowData.Count);
                var rowResolved = new ItemList();

                foreach (string code in rowData)
                {
                    rowCodes.Add(code);
                    var resolved = itemDb?.FindProvidingItemForCode(code);
                    var modelRef = resolved != null
                        ? new ModelReference<ITrackableItem>(holder, resolved)
                        : new ModelReference<ITrackableItem>(holder);
                    rowRefs.Add(modelRef);
                    rowResolved.Add(modelRef.Target);
                }

                mRowCodes.Add(rowCodes);
                mRowRefs.Add(rowRefs);
                mRows.Add(rowResolved);
            }
        }

        public void ResolveTargets()
        {
            mRows.Clear();
            foreach (var refRow in mRowRefs)
            {
                var resolved = new ItemList();
                foreach (var modelRef in refRow)
                    resolved.Add(modelRef.Target);
                mRows.Add(resolved);
            }
            NotifyPropertyChanged(nameof(Rows));
        }
    }
}
