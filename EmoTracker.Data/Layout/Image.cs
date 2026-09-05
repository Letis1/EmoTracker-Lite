using EmoTracker.Core;
using EmoTracker.Data.Media;

namespace EmoTracker.Data.Layout
{
    public class Image : LayoutItem
    {
        private ImageReference _content;
        public ImageReference Content
        {
            get => _content;
            set => SetProperty(ref _content, value);
        }

        internal void InitializePack(ImageReference content)
        {
            _content = content;
        }
    }
}
