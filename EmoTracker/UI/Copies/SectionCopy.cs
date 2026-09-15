using EmoTracker.Data;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Media;

namespace EmoTracker.UI
{
    public sealed class SectionCopy : CopyBase
    {
        public SectionCopy(Section model)
        {
            Model = model;
        }

        public Section Model { get; }

        string mName;
        public string Name => mName;

        ImageReference mThumbnail;
        public ImageReference Thumbnail => mThumbnail;

        bool mVisible;
        public bool Visible => mVisible;

        AccessibilityLevel mAccessibilityLevel;
        public AccessibilityLevel AccessibilityLevel => mAccessibilityLevel;

        ITrackableItem mGateItem;
        public ITrackableItem GateItem => mGateItem;

        ITrackableItem mHostedItem;
        public ITrackableItem HostedItem => mHostedItem;

        ITrackableItem mCapturedItem;
        public ITrackableItem CapturedItem => mCapturedItem;

        bool mCaptureItem;
        public bool CaptureItem => mCaptureItem;

        string mItemCaptureLayout;
        public string ItemCaptureLayout => mItemCaptureLayout;

        uint mChestCount;
        public uint ChestCount => mChestCount;

        uint mAvailableChestCount;
        public uint AvailableChestCount => mAvailableChestCount;

        bool mClearAsGroup;
        public bool ClearAsGroup => mClearAsGroup;

        bool mAlwaysAllowChestManipulation;
        public bool AlwaysAllowChestManipulation => mAlwaysAllowChestManipulation;

        ImageReference mOpenChestImage;
        public ImageReference OpenChestImage => mOpenChestImage;

        ImageReference mClosedChestImage;
        public ImageReference ClosedChestImage => mClosedChestImage;

        ImageReference mUnavailableOpenChestImage;
        public ImageReference UnavailableOpenChestImage => mUnavailableOpenChestImage;

        ImageReference mUnavailableClosedChestImage;
        public ImageReference UnavailableClosedChestImage => mUnavailableClosedChestImage;

        internal void Apply(SectionSnapshot snapshot)
        {
            Set(ref mName, snapshot.Name, nameof(Name));
            Set(ref mThumbnail, snapshot.Thumbnail, nameof(Thumbnail));
            Set(ref mVisible, snapshot.Visible, nameof(Visible));
            Set(ref mAccessibilityLevel, snapshot.AccessibilityLevel, nameof(AccessibilityLevel));
            Set(ref mGateItem, snapshot.GateItem, nameof(GateItem));
            Set(ref mHostedItem, snapshot.HostedItem, nameof(HostedItem));
            Set(ref mCapturedItem, snapshot.CapturedItem, nameof(CapturedItem));
            Set(ref mCaptureItem, snapshot.CaptureItem, nameof(CaptureItem));
            Set(ref mItemCaptureLayout, snapshot.ItemCaptureLayout, nameof(ItemCaptureLayout));
            Set(ref mChestCount, snapshot.ChestCount, nameof(ChestCount));
            Set(ref mAvailableChestCount, snapshot.AvailableChestCount, nameof(AvailableChestCount));
            Set(ref mClearAsGroup, snapshot.ClearAsGroup, nameof(ClearAsGroup));
            Set(ref mAlwaysAllowChestManipulation, snapshot.AlwaysAllowChestManipulation, nameof(AlwaysAllowChestManipulation));
            Set(ref mOpenChestImage, snapshot.OpenChestImage, nameof(OpenChestImage));
            Set(ref mClosedChestImage, snapshot.ClosedChestImage, nameof(ClosedChestImage));
            Set(ref mUnavailableOpenChestImage, snapshot.UnavailableOpenChestImage, nameof(UnavailableOpenChestImage));
            Set(ref mUnavailableClosedChestImage, snapshot.UnavailableClosedChestImage, nameof(UnavailableClosedChestImage));
        }
    }
}
