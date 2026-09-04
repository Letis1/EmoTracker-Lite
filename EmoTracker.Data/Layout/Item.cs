using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Data;
using EmoTracker.Data.JSON;
using Newtonsoft.Json.Linq;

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

        protected override bool TryParseInternal(JObject data, IGamePackage package)
        {
            var itemDb = (this.OwnerState as Sessions.TrackerState)?.Items;
            var resolved = itemDb?.FindProvidingItemForCode(data.GetValue<string>("item"));
            mData = resolved;
            return true;
        }
    }
}
