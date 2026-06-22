using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Media;
using EmoTracker.Data.Sessions;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Data.Layout
{
    [JsonTypeTags("button_popup")]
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

        ModelReference<Layout> mLayoutRef;

        public ButtonPopup()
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
            _style = data.GetEnumValue<ButtonStyle>("style", ButtonStyle.Settings);
            _image = ImageReference.FromPackRelativePath(
                (this.OwnerState as TrackerState)?.PackageInstance,
                data.GetValue<string>("image"),
                data.GetValue<string>("image_filter"));
            _popupBackground = data.GetValue<string>("popup_background", "#ff212121");
            _maskInput = data.GetValue<bool>("mask_input", false);
            _layoutKey = data.GetValue<string>("layout");

            var layouts = (this.OwnerState as TrackerState)?.Layouts;
            var resolved = layouts?.FindLayout(_layoutKey);
            mLayoutRef.Set(resolved);
            return true;
        }
    }
}
