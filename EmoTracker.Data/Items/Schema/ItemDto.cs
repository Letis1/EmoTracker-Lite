#nullable enable
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EmoTracker.Data.Items.Schema;

public abstract record ItemStageDto
{
    public required string Img { get; init; }
    public string? ImgMods { get; init; }
    public string? DisabledImg { get; init; }
    public string? DisabledImgMods { get; init; }
    public string? SecondaryCodes { get; init; }
    public bool? InheritCodes { get; init; }
}

public sealed record ProgressiveStageDto : ItemStageDto
{
    public string? Codes { get; init; }
}

public sealed record ProgressiveToggleStageDto : ItemStageDto
{
    public required string Codes { get; init; }
}

public abstract record ItemDto
{
    public const string TypeProperty = "type";
    public const string NameProperty = "name";

    public required string Name { get; init; }
    public required string Type { get; init; }
    public bool? Capturable { get; init; }
    public bool? MaskInput { get; init; }
    public bool? IgnoreUserInput { get; init; }
    public string? DisabledImageFilter { get; init; }
    public string[]? PhoneticSubstitutes { get; init; }

    // Packs ship keys the engine does not read for the type they are on,
    // including misspellings. Capturing them keeps the parse a faithful
    // record of the file rather than of the subset we model.
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? UnmodelledProperties { get; init; }
}

public sealed record ToggleItemDto : ItemDto
{
    public const string Key = "toggle";
    public required string Img { get; init; }
    public required string Codes { get; init; }
    public string? ImgMods { get; init; }
    public string? DisabledImg { get; init; }
    public string? DisabledImgMods { get; init; }
    public string? DisabledImgSpec { get; init; }
    public string? Consume { get; init; }
    public bool? Loop { get; init; }
    public bool? InitialActiveState { get; init; }
}

public sealed record StaticItemDto : ItemDto
{
    public const string Key = "static";
    public required string Img { get; init; }
    public required string Codes { get; init; }
    public string? ImgMods { get; init; }
}

public sealed record ConsumableItemDto : ItemDto
{
    public const string Key = "consumable";
    public required string Img { get; init; }
    public required string Codes { get; init; }
    public string? ImgMods { get; init; }
    public string? DisabledImg { get; init; }
    public string? DisabledImgMods { get; init; }
    public int? MaxQuantity { get; init; }
    public int? MinQuantity { get; init; }
    public int? InitialQuantity { get; init; }
    public int? Increment { get; init; }
    public bool? SwapActions { get; init; }
    public bool? DisplayAsFractionOfMax { get; init; }
}

public sealed record ProgressiveItemDto : ItemDto
{
    public const string Key = "progressive";
    public required ProgressiveStageDto[] Stages { get; init; }
    public bool? Loop { get; init; }
    public bool? AllowDisabled { get; init; }
    public string? DisabledImgMods { get; init; }
    public int? InitialStageIdx { get; init; }
}

public sealed record ProgressiveToggleItemDto : ItemDto
{
    public const string Key = "progressive_toggle";
    public required ProgressiveToggleStageDto[] Stages { get; init; }
    public bool? SwapActions { get; init; }
    public bool? InitialActiveState { get; init; }
    public int? InitialStageIdx { get; init; }
}

public sealed record ToggleBadgedItemDto : ItemDto
{
    public const string Key = "toggle_badged";
    public required string BaseItem { get; init; }
    public required string Img { get; init; }
    public required string Codes { get; init; }
    public string? ImgMods { get; init; }
    public string? DisabledImg { get; init; }
    public string? DisabledImgMods { get; init; }
    public string? DisabledImgSpec { get; init; }
    public bool? InitialActiveState { get; init; }
}

public sealed record CompositeToggleImageDto
{
    public required string Img { get; init; }
    public required bool Left { get; init; }
    public required bool Right { get; init; }
    public string? ImgMods { get; init; }
}

public sealed record CompositeToggleItemDto : ItemDto
{
    public const string Key = "composite_toggle";
    public required string Codes { get; init; }
    public required string ItemLeft { get; init; }
    public required string ItemRight { get; init; }
    public required CompositeToggleImageDto[] Images { get; init; }
}

public sealed record SectionChestsItemDto : ItemDto
{
    public const string Key = "sectionchests";
    public required string Codes { get; init; }
    public required string Section { get; init; }
}

public sealed record BlankItemDto : ItemDto
{
    public const string Key = "blank";
}

public sealed record CustomItemDto : ItemDto
{
    public required JsonElement RawJson { get; init; }
}
