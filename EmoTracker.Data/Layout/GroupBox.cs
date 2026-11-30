using System.Collections.Generic;

namespace EmoTracker.Data.Layout;

public class GroupBox : Container
{
    string _header;

    public string Header
    {
        get => _header;
        set => SetProperty(ref _header, value);
    }

    string _headerBackground = "#212121";

    public string HeaderBackground
    {
        get => _headerBackground;
        set => SetProperty(ref _headerBackground, value);
    }

    LayoutItem _headerContent;

    public LayoutItem HeaderContent
    {
        get => _headerContent;
        set => SetProperty(ref _headerContent, value);
    }

    internal void InitializePack(string header, string headerBackground, LayoutItem headerContent,
        IEnumerable<LayoutItem> children)
    {
        base.InitializePack(children);

        _header = header;
        _headerBackground = headerBackground;
        _headerContent = headerContent;
    }
}
