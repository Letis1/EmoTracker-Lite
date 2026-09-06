#nullable enable
using System.Collections.Generic;

namespace EmoTracker.Data.Packages.Schema;

// Versions and the platform stay strings here. The manifest carries whatever the pack
// author wrote, and an unparseable value falls back to a default rather than failing load.
public sealed record ManifestDto
{
    public string? Name { get; init; }
    public string? Platform { get; init; }
    public string? GameName { get; init; }
    public string? GameVariant { get; init; }
    public string? Author { get; init; }
    public bool? EnableUnsafeScripting { get; init; }

    public string? Uid { get; init; }
    public string? PackageUid { get; init; }

    public string? Version { get; init; }
    public string? PackageVersion { get; init; }
    public string? LayoutEngineVersion { get; init; }

    public IReadOnlyList<string>? AutoTrackerProviders { get; init; }

    // Enumeration order is the order the variants appear in the file, which is the order
    // they are offered in the switcher.
    public Dictionary<string, ManifestVariantDto>? Variants { get; init; }
}

public sealed record ManifestVariantDto
{
    public string? DisplayName { get; init; }
}
