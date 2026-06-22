#nullable enable

namespace EmoTracker.Data.Locations.Schema;

public sealed record MapLocationDto
{
    public const string MapProperty = "map";

    public string? Map { get; init; }
    public double? X { get; init; }
    public double? Y { get; init; }
    public double? Size { get; init; }
    public double? BadgeSize { get; init; }
    public string? BadgeAlignment { get; init; }
    public string? BadgeOffset { get; init; }
    public bool? EnableBadgeHitTest { get; init; }
    public string[] ForceVisibilityRules { get; init; } = [];
    public string[] ForceInvisibilityRules { get; init; } = [];
    public string[] RestrictVisibilityRules { get; init; } = [];
    // deprecated alias for restrict_visibility_rules; kept for lossless parse
    public string[] VisibilityRules { get; init; } = [];
}

public sealed record SectionDto
{
    public string? Name { get; init; }
    public string? ShortName { get; init; }
    public bool? ClearAsGroup { get; init; }
    public bool? CaptureItem { get; init; }
    public string? CaptureBadgeOffset { get; init; }
    public bool? ClearOnCapture { get; init; }
    public bool? CapturePersist { get; init; }
    public string? HostedItem { get; init; }
    public int? ItemCount { get; init; }
    public string? CaptureItemLayout { get; init; }
    public string[] AccessRules { get; init; } = [];
    public string[] VisibilityRules { get; init; } = [];
    // location_visual_properties
    public string? ChestOpenedImg { get; init; }
    public string? ChestUnopenedImg { get; init; }
    public bool? AlwaysAllowChestManipulation { get; init; }
}

public sealed record LocationDto
{
    public string? Name { get; init; }
    public string? ShortName { get; init; }
    public string? Parent { get; init; }
    public string? Color { get; init; }
    public string[] AccessRules { get; init; } = [];
    public SectionDto[] Sections { get; init; } = [];
    public LocationDto[] Children { get; init; } = [];
    public MapLocationDto[] MapLocations { get; init; } = [];
    // location_visual_properties
    public string? ChestOpenedImg { get; init; }
    public string? ChestUnopenedImg { get; init; }
    public bool? AlwaysAllowChestManipulation { get; init; }
}
