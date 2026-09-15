using EmoTracker.Core;
using System;

namespace EmoTracker.Data.Layout
{
    public class ItemGrid : LayoutItem
    {
        internal static readonly Version MarginFixVersion = new Version("1.0");

        Data.Items.ItemGrid mItemGrid = new Data.Items.ItemGrid();

        public Data.Items.ItemGrid Data
        {
            get { return mItemGrid; }
            set
            {
                if (ReferenceEquals(mItemGrid, value)) { return; }

                if (mItemGrid != null)
                {
                    mItemGrid.PropertyChanged -= OnGridChanged;
                }
                SetProperty(ref mItemGrid, value);
                if (mItemGrid != null)
                {
                    mItemGrid.PropertyChanged += OnGridChanged;
                }
            }
        }

        internal void InitializePack(Data.Items.ItemGrid grid, string legacyMargin)
        {
            mItemGrid = grid;
            mItemGrid.LegacyMargin = legacyMargin;
            mItemGrid.PropertyChanged += OnGridChanged;
        }

        void OnGridChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e) => OwnerState?.RecordChange(this);
    }
}
