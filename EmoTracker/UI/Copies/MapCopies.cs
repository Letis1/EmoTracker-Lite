using EmoTracker.Data.Locations;
using EmoTracker.Data.Media;
using System;
using System.Collections.Generic;
using System.Linq;

namespace EmoTracker.UI
{
    public sealed class MapLocationCopy : CopyBase
    {
        public MapLocationCopy(MapLocation model)
        {
            Model = model;
        }

        public MapLocation Model { get; }

        LocationCopy mLocation;
        public LocationCopy Location => mLocation;

        double mX;
        public double X => mX;

        double mY;
        public double Y => mY;

        double mSize;
        public double Size => mSize;

        double mBorderThickness;
        public double BorderThickness => mBorderThickness;

        double mBadgeSize;
        public double BadgeSize => mBadgeSize;

        Thickness mBadgeMargin;
        public Thickness BadgeMargin => mBadgeMargin;

        double mNoteIndicatorSize;
        public double NoteIndicatorSize => mNoteIndicatorSize;

        bool mForceVisible;
        public bool ForceVisible => mForceVisible;

        bool mForceInvisible;
        public bool ForceInvisible => mForceInvisible;

        internal void Apply(MapLocationSnapshot snapshot, TrackerCopies copies)
        {
            Set(ref mLocation, snapshot.Location != null ? copies.Location(snapshot.Location) : null, nameof(Location));
            Set(ref mX, snapshot.X, nameof(X));
            Set(ref mY, snapshot.Y, nameof(Y));
            Set(ref mSize, snapshot.Size, nameof(Size));
            Set(ref mBorderThickness, snapshot.BorderThickness, nameof(BorderThickness));
            Set(ref mBadgeSize, snapshot.BadgeSize, nameof(BadgeSize));
            Set(ref mBadgeMargin, snapshot.BadgeMargin, nameof(BadgeMargin));
            Set(ref mNoteIndicatorSize, snapshot.NoteIndicatorSize, nameof(NoteIndicatorSize));
            Set(ref mForceVisible, snapshot.ForceVisible, nameof(ForceVisible));
            Set(ref mForceInvisible, snapshot.ForceInvisible, nameof(ForceInvisible));
        }
    }

    public sealed class MapCopy : CopyBase
    {
        public MapCopy(Map model)
        {
            Model = model;
        }

        public Map Model { get; }

        string mName;
        public string Name => mName;

        ImageReference mImage;
        public ImageReference Image => mImage;

        IReadOnlyList<MapLocationCopy> mLocations = Array.Empty<MapLocationCopy>();
        public IReadOnlyList<MapLocationCopy> Locations => mLocations;

        internal void Apply(MapSnapshot snapshot, TrackerCopies copies)
        {
            Set(ref mName, snapshot.Name, nameof(Name));
            Set(ref mImage, snapshot.Image, nameof(Image));
            SetList(ref mLocations, snapshot.Locations.Select(copies.MapLocation).ToArray(), nameof(Locations));
        }
    }
}
