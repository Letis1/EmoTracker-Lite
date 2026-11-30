using EmoTracker.Data.Media;

namespace EmoTracker.Data.Layout;

public class ButtonPopup : LayoutItem
{
    public enum ButtonStyle
    {
        Settings,
        Solid,
        Image,
    }

    ButtonStyle _style = ButtonStyle.Settings;

    public ButtonStyle Style
    {
        get => _style;
        set => SetProperty(ref _style, value);
    }

    ImageReference _image;

    public ImageReference Image
    {
        get => _image;
        set => SetProperty(ref _image, value);
    }

    string _popupBackground = "#ff212121";

    public string PopupBackground
    {
        get => _popupBackground;
        set => SetProperty(ref _popupBackground, value);
    }

    bool _maskInput;

    public bool MaskInput
    {
        get => _maskInput;
        set => SetProperty(ref _maskInput, value);
    }

    public string LayoutKey { get; private set; }

    Layout _layout;

    public Layout Layout
    {
        get => _layout;
        set
        {
            if (ReferenceEquals(_layout, value)) { return; }

            NotifyPropertyChanging();
            _layout = value;
            NotifyPropertyChanged();
        }
    }

    internal void InitializePack(
        ButtonStyle style,
        ImageReference image,
        string popupBackground,
        bool maskInput,
        string layoutKey,
        Layout layout)
    {
        _style = style;
        _image = image;
        _popupBackground = popupBackground;
        _maskInput = maskInput;
        LayoutKey = layoutKey;
        _layout = layout;
    }
}
