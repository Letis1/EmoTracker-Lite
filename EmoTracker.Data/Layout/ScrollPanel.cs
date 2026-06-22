using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Data;
using EmoTracker.Data.JSON;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Data.Layout
{
    [JsonTypeTags("scroll")]
    public class ScrollPanel : Container
    {
        public enum ScrollBarVisibility
        {
            Disabled = 0,
            Auto = 1,
            Hidden = 2,
            Visible = 3
        }

        private ScrollBarVisibility _horizontalScrollBarVisibility = ScrollBarVisibility.Auto;
        public ScrollBarVisibility HorizontalScrollBarVisibility
        {
            get => _horizontalScrollBarVisibility;
            set => SetProperty(ref _horizontalScrollBarVisibility, value);
        }

        private ScrollBarVisibility _verticalScrollBarVisibility = ScrollBarVisibility.Auto;
        public ScrollBarVisibility VerticalScrollBarVisibility
        {
            get => _verticalScrollBarVisibility;
            set => SetProperty(ref _verticalScrollBarVisibility, value);
        }

        protected override bool TryParseInternal(JObject data, IGamePackage package)
        {
            if (!base.TryParseInternal(data, package))
                return false;

            _horizontalScrollBarVisibility = data.GetEnumValue<ScrollBarVisibility>("horizontal_scrollbar_visibility", ScrollBarVisibility.Auto);
            _verticalScrollBarVisibility = data.GetEnumValue<ScrollBarVisibility>("vertical_scrollbar_visibility", ScrollBarVisibility.Auto);

            return true;
        }
    }
}
