using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Data;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Media;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Data.Layout
{
    [JsonTypeTags("image")]
    public class Image : LayoutItem
    {
        private ImageReference _content;
        public ImageReference Content
        {
            get => _content;
            set => SetProperty(ref _content, value);
        }

        protected override bool TryParseInternal(JObject data, IGamePackage package)
        {
            _content = ImageReference.FromPackRelativePath(
                (this.OwnerState as Sessions.TrackerState)?.PackageInstance,
                data.GetValue<string>("image"),
                data.GetValue<string>("image_filter"));
            return true;
        }
    }
}
