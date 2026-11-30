#nullable enable
using EmoTracker.Data.Items;
using EmoTracker.Data.Media;

namespace EmoTracker.UI.Copies;

public sealed class ItemCopy : CopyBase
{
    string? _badgeText;
    string? _badgeTextColor;
    bool _capturable;
    ImageReference? _icon;
    bool _ignoreUserInput;
    bool _maskInput;
    string? _name;
    ImageReference? _potentialIcon;

    public string? Name => _name;

    public ImageReference? Icon => _icon;

    public ImageReference? PotentialIcon => _potentialIcon;

    public string? BadgeText => _badgeText;

    public string? BadgeTextColor => _badgeTextColor;

    public bool MaskInput => _maskInput;

    public bool IgnoreUserInput => _ignoreUserInput;

    public bool Capturable => _capturable;

    internal void Apply(ItemSnapshot snapshot)
    {
        Set(ref _name, snapshot.Name, nameof(Name));
        Set(ref _icon, snapshot.Icon, nameof(Icon));
        Set(ref _potentialIcon, snapshot.PotentialIcon, nameof(PotentialIcon));
        Set(ref _badgeText, snapshot.BadgeText, nameof(BadgeText));
        Set(ref _badgeTextColor, snapshot.BadgeTextColor, nameof(BadgeTextColor));
        Set(ref _maskInput, snapshot.MaskInput, nameof(MaskInput));
        Set(ref _ignoreUserInput, snapshot.IgnoreUserInput, nameof(IgnoreUserInput));
        Set(ref _capturable, snapshot.Capturable, nameof(Capturable));
    }
}
