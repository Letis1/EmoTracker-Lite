#nullable enable
using EmoTracker.Data.Packages;

namespace EmoTracker.UI;

public sealed class PackageListHeader(string name, PackageManager.Game? game)
{
    public string Name { get; } = name;

    public PackageManager.Game? Game { get; internal set; } = game;
}
