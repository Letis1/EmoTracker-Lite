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

    /// <summary>
    /// <see cref="ItemGrid"/> stores its cell data as
    /// <see cref="ModelReference{T}"/>s into the holder layout's owning
    /// state, resolved through its <c>IModelResolver</c> like every other
    /// cross-reference in the data model. Each cell's
    /// <c>ModelReference&lt;ITrackableItem&gt;</c> is bound to the
    /// wrapping <see cref="Layout.ItemGrid"/>.
    /// </summary>
    public class ItemGrid : ObservableObject
    {
        readonly ObservableCollection<ItemList> mRows = new ObservableCollection<ItemList>();
        readonly List<List<ModelReference<ITrackableItem>>> mRowRefs = new List<List<ModelReference<ITrackableItem>>>();

        public IEnumerable<ItemList> Rows => mRows;

        // Snapshot of the parsed item codes per row.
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

        /// <summary>
        /// Parse + populate the grid against <paramref name="holder"/>.
        /// Codes are resolved through <paramref name="holder"/>'s owning
        /// state (or the ambient SessionContext if the holder isn't yet
        /// stamped at parse time). Each cell's resolved item is wrapped in
        /// a <see cref="ModelReference{T}"/> bound to <paramref name="holder"/>
        /// so subsequent reads route through the holder's resolver.
        /// </summary>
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

        /// <summary>
        /// Re-evaluate every cell's ModelReference.Target and refresh the
        /// visible <see cref="Rows"/>.
        /// </summary>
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
