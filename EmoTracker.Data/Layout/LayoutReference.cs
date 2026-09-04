using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Data;
using EmoTracker.Data.JSON;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Data.Layout
{
    public class LayoutReference : LayoutItem
    {
        private string _key;
        public string Key => _key;

        Layout mLayout;

        public Layout Layout
        {
            get { return mLayout; }
            set
            {
                if (ReferenceEquals(mLayout, value)) return;
                NotifyPropertyChanging();
                mLayout = value;
                NotifyPropertyChanged();
            }
        }

        protected override bool TryParseInternal(JObject data, IGamePackage package)
        {
            _key = data.GetValue<string>("key");
            var layouts = (this.OwnerState as Sessions.TrackerState)?.Layouts;
            var resolved = layouts?.FindLayout(_key);
            mLayout = resolved;
            return true;
        }
    }
}
