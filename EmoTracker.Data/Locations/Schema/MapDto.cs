#nullable enable
namespace EmoTracker.Data.Locations.Schema;

public sealed record MapDto
{
    public string? Name { get; init; }
    public string? Img { get; init; }
    public string? ImgMods { get; init; }
    public double? LocationSize { get; init; }
    public double? LocationBorderThickness { get; init; }
}
