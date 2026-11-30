#nullable enable

namespace EmoTracker.Data.Packages.Schema;

// settings.json and the legacy tracker_layout.json carry the same keys, so both read
// into this. Absent stays null: several of these only apply when the pack states them.
public sealed record PackageSettingsDto
{
    public bool? AllowResize { get; init; }
    public string? DisabledImageFilter { get; init; }
    public string? CaptureItemLayoutDefault { get; init; }
    public bool? EnableAccessibilityRuleCaching { get; init; }

    public string? ChestOpenedImg { get; init; }
    public string? ChestUnopenedImg { get; init; }
    public bool? AlwaysAllowChestManipulation { get; init; }
}
