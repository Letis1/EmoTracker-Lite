using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Data;
using EmoTracker.Data.JSON;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Data.Layout
{
    [JsonTypeTags("group")]
    public class GroupBox : Container
    {
        private string _header;
        public string Header
        {
            get => _header;
            set => SetProperty(ref _header, value);
        }

        private string _headerBackground = "#212121";
        public string HeaderBackground
        {
            get => _headerBackground;
            set => SetProperty(ref _headerBackground, value);
        }

        LayoutItem mHeaderContent;
        public LayoutItem HeaderContent
        {
            get { return mHeaderContent; }
            set { SetProperty(ref mHeaderContent, value); }
        }

        protected override bool TryParseInternal(JObject data, IGamePackage package)
        {
            if (!base.TryParseInternal(data, package))
                return false;

            _header = data.GetValue<string>("header", null);
            _headerBackground = data.GetValue<string>("header_background", "#212121");

            if (string.IsNullOrEmpty(Background))
                Background = "#66212121";

            JObject headerContentAsObject = data.GetValue<JObject>("header_content");
            if (headerContentAsObject != null)
                HeaderContent = CreateLayoutItem(headerContentAsObject, package, this.OwnerState);

            return true;
        }
    }
}
