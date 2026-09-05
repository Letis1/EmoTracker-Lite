#nullable enable
namespace EmoTracker.Data.Locations.Definitions;

internal sealed record VisualDefinition(
    string? OpenChestImage,
    string? ClosedChestImage,
    bool? AlwaysAllowChestManipulation,
    bool? AutoUnpinOnClear);

internal sealed record MapLocationDefinition(
    string? MapName,
    double X,
    double Y,
    double Size,
    double BorderThickness,
    double BadgeSize,
    Layout.ContentAlignment? BadgeAlignment,
    double? BadgeOffsetX,
    double? BadgeOffsetY,
    bool AlwaysVisible,
    bool EnableBadgeHitTest,
    string[] RestrictVisibilityRules,
    string[] ForceVisibilityRules,
    string[] ForceInvisibilityRules);

internal sealed record SectionDefinition(
    VisualDefinition Visual,
    string? Name,
    string? ShortName,
    string? ItemCaptureLayout,
    uint ChestCount,
    bool ClearAsGroup,
    bool CaptureItem,
    bool CaptureBadge,
    double CaptureBadgeOffsetX,
    double CaptureBadgeOffsetY,
    bool ClearOnCapture,
    bool CapturePersist,
    bool ShowGateItem,
    string? Thumbnail,
    string? HostedItemCode,
    string? GateItemCode,
    string[] AccessRules,
    string[] VisibilityRules,
    string[] GateAccessRules,
    string[] GateBypassRules);

internal sealed record LocationDefinition(
    VisualDefinition Visual,
    string? Name,
    string? ShortName,
    string? ParentCode,
    string? Color,
    string[] AccessRules,
    SectionDefinition[] Sections,
    MapLocationDefinition[] MapLocations,
    LocationDefinition[] Children);
