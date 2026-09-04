#nullable enable
namespace EmoTracker.Data.Items.Definitions;

internal sealed record ItemCommonDefinition(
    string? Name,
    bool Capturable,
    bool MaskInput,
    bool IgnoreUserInput,
    string? DisabledImageFilter,
    string[]? PhoneticSubstitutes);

internal abstract record ItemDefinition(ItemCommonDefinition Common);

internal sealed record ToggleItemDefinition(
    ItemCommonDefinition Common,
    string? Image,
    string? ImageModifiers,
    string? DisabledImage,
    string? DisabledImageModifiers,
    string? Codes,
    string? ConsumedCode,
    bool Loop,
    bool InitiallyActive) : ItemDefinition(Common);

internal sealed record StaticItemDefinition(
    ItemCommonDefinition Common,
    string? Image,
    string? ImageModifiers,
    string? Codes) : ItemDefinition(Common);

internal sealed record ConsumableItemDefinition(
    ItemCommonDefinition Common,
    string? Image,
    string? ImageModifiers,
    string? DisabledImage,
    string? DisabledImageModifiers,
    string? Codes,
    int MaximumQuantity,
    int MinimumQuantity,
    int InitialQuantity,
    int Increment,
    bool SwapActions,
    bool DisplayAsFractionOfMaximum) : ItemDefinition(Common);

internal sealed record ProgressiveStageDefinition(
    string? Image,
    string? ImageModifiers,
    string? Codes,
    bool InheritCodes);

internal sealed record ProgressiveItemDefinition(
    ItemCommonDefinition Common,
    bool Loop,
    bool AllowDisabled,
    string? DisabledImageModifiers,
    int InitialStageIndex,
    ProgressiveStageDefinition[] Stages) : ItemDefinition(Common);

internal sealed record ProgressiveToggleStageDefinition(
    string? Image,
    string? ImageModifiers,
    string? DisabledImage,
    string? DisabledImageModifiers,
    string? Codes,
    string? SecondaryCodes);

internal sealed record ProgressiveToggleItemDefinition(
    ItemCommonDefinition Common,
    bool SwapActions,
    bool InitiallyActive,
    uint InitialStageIndex,
    ProgressiveToggleStageDefinition[] Stages) : ItemDefinition(Common);

internal sealed record ToggleBadgedItemDefinition(
    ItemCommonDefinition Common,
    string? BaseItemCode,
    string? Image,
    string? ImageModifiers,
    string? DisabledImage,
    string? DisabledImageModifiers,
    string? Codes,
    bool InitiallyActive) : ItemDefinition(Common);

internal sealed record CompositeToggleImageDefinition(
    string? Image,
    string? ImageModifiers,
    bool Left,
    bool Right);

internal sealed record CompositeToggleItemDefinition(
    ItemCommonDefinition Common,
    string? Codes,
    string? LeftItemCode,
    string? RightItemCode,
    CompositeToggleImageDefinition[] Images) : ItemDefinition(Common);

internal sealed record SectionChestsItemDefinition(
    ItemCommonDefinition Common,
    string? Codes,
    string? SectionCode) : ItemDefinition(Common);

internal sealed record BlankItemDefinition(ItemCommonDefinition Common) : ItemDefinition(Common);
