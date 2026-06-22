using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Data;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Media;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Data.Layout
{
    [JsonTypeTags("text")]
    public class TextBlock : LayoutItem
    {
        private string _text;
        public string Text
        {
            get => _text;
            set => SetProperty(ref _text, value);
        }

        private double _fontSize = -1.0;
        public double FontSize
        {
            get => _fontSize;
            set => SetProperty(ref _fontSize, value);
        }

        protected override bool TryParseInternal(JObject data, IGamePackage package)
        {
            _text = data.GetValue<string>("text");
            _fontSize = data.GetValue<double>("font_size", -1.0);
            return true;
        }
    }
}
