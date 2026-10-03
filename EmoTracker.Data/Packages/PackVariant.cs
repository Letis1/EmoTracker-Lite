#nullable enable
using EmoTracker.Core;
using EmoTracker.Data.Sessions;

namespace EmoTracker.Data.Packages;

public sealed class PackVariant : ObservableObject
{
    internal PackVariant(
        GamePack package,
        string uniqueId,
        string displayName,
        PackFiles files)
    {
        Package = package;
        UniqueId = uniqueId;
        DisplayName = displayName;
        Files = files;
    }

    public GamePack Package { get; }

    public string UniqueId { get; }

    public string DisplayName { get; }

    internal PackFiles Files { get; }

    public bool IsActive => ActiveSession.Primary?.PackageInstance?.ActiveVariant == this;
}
