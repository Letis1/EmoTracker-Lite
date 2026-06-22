using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Data;
using EmoTracker.Data.JSON;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Data.Layout
{
    [JsonTypeTags("layout")]
    public class LayoutReference : LayoutItem
    {
        private string _key;
        public string Key => _key;

        ModelReference<Layout> mLayoutRef;

        public LayoutReference()
        {
            mLayoutRef = new ModelReference<Layout>(this);
        }

        public Layout Layout
        {
            get { return mLayoutRef.Target; }
            set
            {
                var current = mLayoutRef.Target;
                if (ReferenceEquals(current, value)) return;
                NotifyPropertyChanging();
                mLayoutRef.Set(value);
                NotifyPropertyChanged();
            }
        }

        protected override bool TryParseInternal(JObject data, IGamePackage package)
        {
            _key = data.GetValue<string>("key");
            var layouts = (this.OwnerState as Sessions.TrackerState)?.Layouts;
            var resolved = layouts?.FindLayout(_key);
            mLayoutRef.Set(resolved);
            return true;
        }
    }
}
