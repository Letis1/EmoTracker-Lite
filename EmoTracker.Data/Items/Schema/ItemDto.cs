#nullable enable
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EmoTracker.Data.Items.Schema;

public sealed record ItemStageDto
{
    public string? Img { get; init; }
    public string? ImgMods { get; init; }
    public string? DisabledImg { get; init; }
    public string? DisabledImgMods { get; init; }
    public string? Codes { get; init; }
    public string? SecondaryCodes { get; init; }
    public bool? InheritCodes { get; init; }
}

public abstract record ItemDto
{
    public const string TypeProperty = "type";
    public const string NameProperty = "name";

    public string? Name { get; init; }
    public string? Type { get; init; }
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
    public string? Img { get; init; }
    public string? ImgMods { get; init; }
    public string? DisabledImg { get; init; }
    public string? DisabledImgMods { get; init; }
    public string? DisabledImgSpec { get; init; }
    public string? Codes { get; init; }
    public string? Consume { get; init; }
    public bool? Loop { get; init; }
    public bool? InitialActiveState { get; init; }
}

public sealed record StaticItemDto : ItemDto
{
    public const string Key = "static";
    public string? Img { get; init; }
    public string? ImgMods { get; init; }
    public string? Codes { get; init; }
}

public sealed record ConsumableItemDto : ItemDto
{
    public const string Key = "consumable";
    public string? Img { get; init; }
    public string? ImgMods { get; init; }
    public string? DisabledImg { get; init; }
    public string? DisabledImgMods { get; init; }
    public string? Codes { get; init; }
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
    public bool? Loop { get; init; }
    public bool? AllowDisabled { get; init; }
    public string? DisabledImgMods { get; init; }
    public int? InitialStageIdx { get; init; }
    public ItemStageDto[]? Stages { get; init; }
}

public sealed record ProgressiveToggleItemDto : ItemDto
{
    public const string Key = "progressive_toggle";
    public bool? SwapActions { get; init; }
    public bool? InitialActiveState { get; init; }
    public int? InitialStageIdx { get; init; }
    public ItemStageDto[]? Stages { get; init; }
}

public sealed record ToggleBadgedItemDto : ItemDto
{
    public const string Key = "toggle_badged";
    public string? BaseItem { get; init; }
    public string? Img { get; init; }
    public string? ImgMods { get; init; }
    public string? DisabledImg { get; init; }
    public string? DisabledImgMods { get; init; }
    public string? DisabledImgSpec { get; init; }
    public string? Codes { get; init; }
    public bool? InitialActiveState { get; init; }
}

public sealed record CompositeToggleImageDto
{
    public string? Img { get; init; }
    public string? ImgMods { get; init; }
    public bool? Left { get; init; }
    public bool? Right { get; init; }
}

public sealed record CompositeToggleItemDto : ItemDto
{
    public const string Key = "composite_toggle";
    public string? Codes { get; init; }
    public string? ItemLeft { get; init; }
    public string? ItemRight { get; init; }
    public CompositeToggleImageDto[]? Images { get; init; }
}

public sealed record SectionChestsItemDto : ItemDto
{
    public const string Key = "sectionchests";
    public string? Codes { get; init; }
    public string? Section { get; init; }
}

public sealed record BlankItemDto : ItemDto
{
    public const string Key = "blank";
}

public sealed record CustomItemDto : ItemDto
{
    public required JsonElement RawJson { get; init; }
}
