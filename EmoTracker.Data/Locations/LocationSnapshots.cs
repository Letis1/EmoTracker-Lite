using EmoTracker.Data.Media;
using System.Collections.Generic;
using System.Linq;

namespace EmoTracker.Data.Locations
{
    public sealed record BadgeSnapshot(ImageReference Image, double OffsetX, double OffsetY);

    public sealed record LocationSnapshot(
        Location Model,
        string Name,
        string ShortName,
        string Color,
        bool Pinned,
        AccessibilityLevel AccessibilityLevel,
        bool HasVisibleSections,
        bool HasAvailableItems,
        IReadOnlyList<Section> Sections,
        IReadOnlyList<BadgeSnapshot> Badges,
        bool NotesEmpty)
    {
        internal static LocationSnapshot Of(Location location)
        {
            return new LocationSnapshot(
                location,
                location.Name,
                location.ShortName,
                location.Color,
                location.Pinned,
                location.AccessibilityLevel,
                location.HasVisibleSections,
                location.HasAvailableItems,
                location.Sections.ToArray(),
                location.BadgeItems.Select(b => new BadgeSnapshot(b.Image, b.OffsetX, b.OffsetY)).ToArray(),
                location.NoteTakingSite.Empty);
        }
    }

    public sealed record SectionSnapshot(
        Section Model,
        string Name,
        ImageReference Thumbnail,
        bool Visible,
        AccessibilityLevel AccessibilityLevel,
        ITrackableItem GateItem,
        ITrackableItem HostedItem,
        ITrackableItem CapturedItem,
        bool CaptureItem,
        string ItemCaptureLayout,
        uint ChestCount,
        uint AvailableChestCount,
        bool ClearAsGroup,
        bool AlwaysAllowChestManipulation,
        ImageReference OpenChestImage,
        ImageReference ClosedChestImage,
        ImageReference UnavailableOpenChestImage,
        ImageReference UnavailableClosedChestImage)
    {
        internal static SectionSnapshot Of(Section section)
        {
            return new SectionSnapshot(
                section,
                section.Name,
                section.Thumbnail,
                section.Visible,
                section.AccessibilityLevel,
                section.GateItem,
                section.HostedItem,
                section.CapturedItem,
                section.CaptureItem,
                section.ItemCaptureLayout,
                section.ChestCount,
                section.AvailableChestCount,
                section.ClearAsGroup,
                section.AlwaysAllowChestManipulation,
                section.OpenChestImage,
                section.ClosedChestImage,
                section.UnavailableOpenChestImage,
                section.UnavailableClosedChestImage);
        }
    }

    public sealed record MapLocationSnapshot(
        MapLocation Model,
        Location Location,
        double X,
        double Y,
        double Size,
        double BorderThickness,
        double BadgeSize,
        Thickness BadgeMargin,
        double NoteIndicatorSize,
        bool ForceVisible,
        bool ForceInvisible)
    {
        internal static MapLocationSnapshot Of(MapLocation mapLocation)
        {
            return new MapLocationSnapshot(
                mapLocation,
                mapLocation.Location,
                mapLocation.X,
                mapLocation.Y,
                mapLocation.Size,
                mapLocation.BorderThickness,
                mapLocation.BadgeSize,
                mapLocation.BadgeMargin,
                mapLocation.NoteIndicatorSize,
                mapLocation.ForceVisible,
                mapLocation.ForceInvisible);
        }
    }

    public sealed record MapSnapshot(Map Model, string Name, ImageReference Image, IReadOnlyList<MapLocation> Locations)
    {
        internal static MapSnapshot Of(Map map)
        {
            return new MapSnapshot(map, map.Name, map.Image, map.Locations.ToArray());
        }
    }
}
