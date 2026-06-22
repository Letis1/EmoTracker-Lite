using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Data;
using EmoTracker.Data.JSON;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Data.Layout
{
    [JsonTypeTags("item")]
    public class Item : LayoutItem
    {
        ModelReference<ITrackableItem> mDataRef;

        public Item()
        {
            mDataRef = new ModelReference<ITrackableItem>(this);
        }

        public ITrackableItem Data
        {
            get { return mDataRef.Target; }
            set
            {
                var current = mDataRef.Target;
                if (ReferenceEquals(current, value)) return;
                NotifyPropertyChanging();
                mDataRef.Set(value);
                NotifyPropertyChanged();
            }
        }

        protected override bool TryParseInternal(JObject data, IGamePackage package)
        {
            var itemDb = (this.OwnerState as Sessions.TrackerState)?.Items;
            var resolved = itemDb?.FindProvidingItemForCode(data.GetValue<string>("item"));
            mDataRef.Set(resolved);
            return true;
        }
    }
}
