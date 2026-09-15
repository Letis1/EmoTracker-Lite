using EmoTracker.Data.Items;
using EmoTracker.Data.Media;
using System.Collections.Generic;
using System.ComponentModel;

namespace EmoTracker.UI
{
    // The UI thread's copy of a tracker item. TrackerView keeps it current.
    public sealed class ItemView : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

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

        void Set<T>(ref T field, T value, string propertyName)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
                return;

            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
