using EmoTracker.Data.Media;

namespace EmoTracker.Data.Items
{
    // An item's displayed values, read on the tracker thread for the UI to copy.
    public sealed record ItemSnapshot(
        ITrackableItem Item,
        string Name,
        ImageReference Icon,
        ImageReference PotentialIcon,
        string BadgeText,
        string BadgeTextColor,
        bool MaskInput,
        bool IgnoreUserInput,
        bool Capturable)
    {
        internal static ItemSnapshot Of(ITrackableItem item)
        {
            return new ItemSnapshot(
                item,
                item.Name,
                item.Icon,
                item.PotentialIcon,
                item.BadgeText,
                item.BadgeTextColor,
                (item as ItemBase)?.MaskInput ?? false,
                item.IgnoreUserInput,
                item.Capturable);
        }
    }
}
