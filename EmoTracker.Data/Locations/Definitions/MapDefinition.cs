#nullable enable
namespace EmoTracker.Data.Locations.Definitions;

internal sealed record MapDefinition(
    string? Name,
    string? Image,
    string? ImageMods,
    double LocationSize,
    double LocationBorderThickness);
