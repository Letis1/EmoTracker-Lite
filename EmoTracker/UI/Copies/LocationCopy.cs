using EmoTracker.Core.Services;
using EmoTracker.Data;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Notes;
using System;
using System.Collections.Generic;
using System.Linq;

namespace EmoTracker.UI
{
    public sealed class LocationCopy : CopyBase
    {
        public LocationCopy(Location model)
        {
            Model = model;
        }

        public Location Model { get; }

        public NoteTakingSite NoteTakingSite => Model.NoteTakingSite;

        string mName;
        public string Name => mName;

        string mShortName;
        public string ShortName => mShortName;

        string mColor;
        public string Color => mColor;

        bool mPinned;
        public bool Pinned
        {
            get => mPinned;
            // The copy changes when the next batch confirms the model's value.
            set => TrackerDispatch.Post(() => Model.Pinned = value);
        }

        AccessibilityLevel mAccessibilityLevel;
        public AccessibilityLevel AccessibilityLevel => mAccessibilityLevel;

        bool mHasVisibleSections;
        public bool HasVisibleSections => mHasVisibleSections;

        bool mHasAvailableItems;
        public bool HasAvailableItems => mHasAvailableItems;

        IReadOnlyList<SectionCopy> mSections = Array.Empty<SectionCopy>();
        public IReadOnlyList<SectionCopy> Sections => mSections;

        IReadOnlyList<BadgeSnapshot> mBadgeItems = Array.Empty<BadgeSnapshot>();
        public IReadOnlyList<BadgeSnapshot> BadgeItems => mBadgeItems;

        bool mNotesEmpty = true;
        public bool NotesEmpty => mNotesEmpty;

        internal void Apply(LocationSnapshot snapshot, TrackerCopies copies)
        {
            Set(ref mName, snapshot.Name, nameof(Name));
            Set(ref mShortName, snapshot.ShortName, nameof(ShortName));
            Set(ref mColor, snapshot.Color, nameof(Color));
            Set(ref mPinned, snapshot.Pinned, nameof(Pinned));
            Set(ref mAccessibilityLevel, snapshot.AccessibilityLevel, nameof(AccessibilityLevel));
            Set(ref mHasVisibleSections, snapshot.HasVisibleSections, nameof(HasVisibleSections));
            Set(ref mHasAvailableItems, snapshot.HasAvailableItems, nameof(HasAvailableItems));
            SetList(ref mSections, snapshot.Sections.Select(copies.Section).ToArray(), nameof(Sections));
            SetList(ref mBadgeItems, snapshot.Badges, nameof(BadgeItems));
            Set(ref mNotesEmpty, snapshot.NotesEmpty, nameof(NotesEmpty));
        }
    }
}
