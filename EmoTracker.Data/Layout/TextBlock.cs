namespace EmoTracker.Data.Layout;

public class TextBlock : LayoutItem
{
    string _text;

    public string Text
    {
        get => _text;
        set => SetProperty(ref _text, value);
    }

    double _fontSize = -1.0;

    public double FontSize
    {
        get => _fontSize;
        set => SetProperty(ref _fontSize, value);
    }

    internal void InitializePack(string text, double fontSize)
    {
        _text = text;
        _fontSize = fontSize;
    }
}
