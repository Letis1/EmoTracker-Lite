using EmoTracker.Data.Items;
using EmoTracker.Data.Media;

namespace EmoTracker.UI
{
    public sealed class ItemCopy : CopyBase
    {
        string mName;
        public string Name => mName;

        ImageReference mIcon;
        public ImageReference Icon => mIcon;

        ImageReference mPotentialIcon;
        public ImageReference PotentialIcon => mPotentialIcon;

        string mBadgeText;
        public string BadgeText => mBadgeText;

        string mBadgeTextColor;
        public string BadgeTextColor => mBadgeTextColor;

        bool mMaskInput;
        public bool MaskInput => mMaskInput;

        bool mIgnoreUserInput;
        public bool IgnoreUserInput => mIgnoreUserInput;

        bool mCapturable;
        public bool Capturable => mCapturable;

        internal void Apply(ItemSnapshot snapshot)
        {
            Set(ref mName, snapshot.Name, nameof(Name));
            Set(ref mIcon, snapshot.Icon, nameof(Icon));
            Set(ref mPotentialIcon, snapshot.PotentialIcon, nameof(PotentialIcon));
            Set(ref mBadgeText, snapshot.BadgeText, nameof(BadgeText));
            Set(ref mBadgeTextColor, snapshot.BadgeTextColor, nameof(BadgeTextColor));
            Set(ref mMaskInput, snapshot.MaskInput, nameof(MaskInput));
            Set(ref mIgnoreUserInput, snapshot.IgnoreUserInput, nameof(IgnoreUserInput));
            Set(ref mCapturable, snapshot.Capturable, nameof(Capturable));
        }
    }
}
