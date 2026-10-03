#nullable enable
using EmoTracker.Data.Locations;
using EmoTracker.Data.Media;
using System.Collections.Generic;
using System.Linq;

namespace EmoTracker.UI;

public sealed class MapLocationCopy(MapLocation model) : CopyBase
{
    Thickness _badgeMargin;
    double _badgeSize;
    double _borderThickness;
    bool _forceInvisible;
    bool _forceVisible;
    LocationCopy? _location;
    double _noteIndicatorSize;
    double _size;
    double _x;
    double _y;

    public MapLocation Model { get; } = model;

    public LocationCopy? Location => _location;

    public double X => _x;

    public double Y => _y;

    public double Size => _size;

    public double BorderThickness => _borderThickness;

    public double BadgeSize => _badgeSize;

    public Thickness BadgeMargin => _badgeMargin;

    public double NoteIndicatorSize => _noteIndicatorSize;

    public bool ForceVisible => _forceVisible;

    public bool ForceInvisible => _forceInvisible;

    internal void Apply(MapLocationSnapshot snapshot, TrackerCopies copies)
    {
        LocationCopy? location = snapshot.Location == null ? null : copies.Location(snapshot.Location);

        Set(ref _location, location, nameof(Location));
        Set(ref _x, snapshot.X, nameof(X));
        Set(ref _y, snapshot.Y, nameof(Y));
        Set(ref _size, snapshot.Size, nameof(Size));
        Set(ref _borderThickness, snapshot.BorderThickness, nameof(BorderThickness));
        Set(ref _badgeSize, snapshot.BadgeSize, nameof(BadgeSize));
        Set(ref _badgeMargin, snapshot.BadgeMargin, nameof(BadgeMargin));
        Set(ref _noteIndicatorSize, snapshot.NoteIndicatorSize, nameof(NoteIndicatorSize));
        Set(ref _forceVisible, snapshot.ForceVisible, nameof(ForceVisible));
        Set(ref _forceInvisible, snapshot.ForceInvisible, nameof(ForceInvisible));
    }
}

public sealed class MapCopy(Map model) : CopyBase
{
    ImageReference? _image;
    IReadOnlyList<MapLocationCopy> _locations = [];
    string? _name;

    public Map Model { get; } = model;

    public string? Name => _name;

    public ImageReference? Image => _image;

    public IReadOnlyList<MapLocationCopy> Locations => _locations;

    internal void Apply(MapSnapshot snapshot, TrackerCopies copies)
    {
        Set(ref _name, snapshot.Name, nameof(Name));
        Set(ref _image, snapshot.Image, nameof(Image));
        SetList(ref _locations, snapshot.Locations.Select(copies.MapLocation).ToArray(), nameof(Locations));
    }
}
