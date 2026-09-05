using EmoTracker.Core;

namespace EmoTracker.Data.Layout
{
    public class Item : LayoutItem
    {
        ITrackableItem mData;

        public ITrackableItem Data
        {
            get { return mData; }
            set
            {
                if (ReferenceEquals(mData, value)) return;
                NotifyPropertyChanging();
                mData = value;
                NotifyPropertyChanged();
            }
        }

        internal void InitializePack(ITrackableItem data)
        {
            mData = data;
        }
    }
}
