using EmoTracker.Data.Media;
using EmoTracker.Data.Sessions;
using System.Collections.Generic;

namespace EmoTracker.Data.Items;

public class StaticItem : ItemBase
{
    readonly CodeProvider _codeProvider = new CodeProvider();

    public StaticItem()
    {
        Capturable = false;
    }

    public StaticItem(TrackerState state)
    {
        Capturable = false;
        OwnerState = state;
    }

    public override bool CanProvideCode(string code)
    {
        return _codeProvider.ProvidesCode(code);
    }

    public override IEnumerable<string> GetAllProvidedCodes()
    {
        return _codeProvider.ProvidedCodes;
    }

    public override void OnLeftClick()
    {
    }

    public override void OnRightClick()
    {
    }

    public override uint ProvidesCode(string code)
    {
        return _codeProvider.ProvidesCode(code) ? 1 : (uint)0;
    }

    public override void AdvanceToCode(string code = null)
    {
    }

    internal void InitializePack(ImageReference icon, string codes)
    {
        Icon = icon;
        _codeProvider.AddCodes(codes);
    }
}
