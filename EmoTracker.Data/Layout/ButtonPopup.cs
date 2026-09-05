using EmoTracker.Core;
using EmoTracker.Data.Media;

namespace EmoTracker.Data.Layout
{
    public class ButtonPopup : LayoutItem
    {
        public enum ButtonStyle
        {
            Settings,
            Solid,
            Image
        }

        private ButtonStyle _style = ButtonStyle.Settings;
        public ButtonStyle Style
        {
            get => _style;
            set => SetProperty(ref _style, value);
        }

        private ImageReference _image;
        public ImageReference Image
        {
            get => _image;
            set => SetProperty(ref _image, value);
        }

        private string _popupBackground = "#ff212121";
        public string PopupBackground
        {
            get => _popupBackground;
            set => SetProperty(ref _popupBackground, value);
        }

        private bool _maskInput;
        public bool MaskInput
        {
            get => _maskInput;
            set => SetProperty(ref _maskInput, value);
        }

        private string _layoutKey;
        public string LayoutKey => _layoutKey;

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

        internal void InitializePack(ButtonStyle style, ImageReference image, string popupBackground, bool maskInput, string layoutKey, Layout layout)
        {
            _style = style;
            _image = image;
            _popupBackground = popupBackground;
            _maskInput = maskInput;
            _layoutKey = layoutKey;
            mLayout = layout;
        }
    }
}
