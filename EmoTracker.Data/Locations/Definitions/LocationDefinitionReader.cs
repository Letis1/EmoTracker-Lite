#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EmoTracker.Data.Locations.Schema;

namespace EmoTracker.Data.Locations.Definitions;

internal static class LocationDefinitionReader
{
    public static IReadOnlyList<LocationDefinition> Read(string json)
        => LocationSchema.ParseLocationList(json).Select(Normalize).ToArray();

    internal static LocationDefinition Normalize(LocationDto dto)
        => new(
            new VisualDefinition(
                dto.ChestOpenedImg,
                dto.ChestUnopenedImg,
                dto.AlwaysAllowChestManipulation,
                dto.AutoUnpinOnClear),
            dto.Name,
            dto.ShortName,
            string.IsNullOrWhiteSpace(dto.Parent) ? null : dto.Parent,
            string.IsNullOrWhiteSpace(dto.Color) ? null : dto.Color,
            dto.AccessRules ?? [],
            (dto.Sections ?? []).Select(NormalizeSection).ToArray(),
            (dto.MapLocations ?? []).Select(NormalizeMapLocation).ToArray(),
            (dto.Children ?? []).Select(Normalize).ToArray());

    static SectionDefinition NormalizeSection(SectionDto dto)
    {
        (double x, double y)? captureOffset = ParseOffset(dto.CaptureBadgeOffset, 2);

        return new SectionDefinition(
            new VisualDefinition(
                dto.ChestOpenedImg,
                dto.ChestUnopenedImg,
                dto.AlwaysAllowChestManipulation,
                dto.AutoUnpinOnClear),
            dto.Name,
            dto.ShortName,
            dto.CaptureItemLayout,
            dto.ItemCount is > 0 ? (uint)dto.ItemCount.Value : 0,
            dto.ClearAsGroup ?? true,
            dto.CaptureItem ?? false,
            captureOffset.HasValue,
            captureOffset?.x ?? 0.0,
            captureOffset?.y ?? 0.0,
            dto.ClearOnCapture ?? false,
            dto.CapturePersist ?? false,
            dto.ShowGateItem ?? true,
            string.IsNullOrWhiteSpace(dto.Thumbnail) ? null : dto.Thumbnail,
            dto.HostedItem,
            dto.GateItem,
            dto.AccessRules ?? [],
            dto.VisibilityRules ?? [],
            dto.GateAccessRules ?? [],
            dto.GateBypassRules ?? []);
    }

    static MapLocationDefinition NormalizeMapLocation(MapLocationDto dto)
    {
        (double x, double y)? badgeOffset = ParseOffset(dto.BadgeOffset, 2, atLeast: true);

        return new MapLocationDefinition(
            dto.Map,
            dto.X ?? 0.0,
            dto.Y ?? 0.0,
            dto.Size ?? -1.0,
            dto.BorderThickness ?? -1.0,
            dto.BadgeSize ?? -1.0,
            ParseAlignment(dto.BadgeAlignment),
            badgeOffset?.x,
            badgeOffset?.y,
            dto.AlwaysVisible ?? false,
            dto.EnableBadgeHitTest ?? false,
            dto.RestrictVisibilityRules is { Length: > 0 } restrict ? restrict : dto.VisibilityRules ?? [],
            dto.ForceVisibilityRules ?? [],
            dto.ForceInvisibilityRules ?? []);
    }

    // An unparsable alignment leaves the map location on its own default, unlike the
    // layout enums, which fall to the zero member.
    static Layout.ContentAlignment? ParseAlignment(string? raw)
        => !string.IsNullOrEmpty(raw) && Enum.TryParse(raw, true, out Layout.ContentAlignment parsed)
            ? parsed
            : null;

    static (double x, double y)? ParseOffset(string? raw, int parts, bool atLeast = false)
    {
        if (string.IsNullOrEmpty(raw))
            return null;

        string[] tokens = raw.Split(',');
        if (atLeast ? tokens.Length < parts : tokens.Length != parts)
            return null;

        if (double.TryParse(tokens[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double x)
            && double.TryParse(tokens[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double y))
            return (x, y);

        return null;
    }
}
