#nullable enable
using System.Collections.Generic;
using System.Linq;
using EmoTracker.Data.Locations.Schema;

namespace EmoTracker.Data.Locations.Definitions;

internal static class MapDefinitionReader
{
    public static IReadOnlyList<MapDefinition> Read(string json)
        => MapSchema.ParseMapList(json).Select(Normalize).ToArray();

    internal static MapDefinition Normalize(MapDto dto)
        => new(
            dto.Name,
            dto.Img,
            dto.ImgMods,
            dto.LocationSize ?? 70.0,
            dto.LocationBorderThickness ?? 8.0);
}
