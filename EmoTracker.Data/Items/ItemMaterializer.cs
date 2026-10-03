#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using EmoTracker.Data.Items.Schema.V1;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Media;
using EmoTracker.Data.Sessions;

namespace EmoTracker.Data.Items;

internal static class ItemMaterializer
{
    // Null for a type the engine does not build from JSON; packs create those from Lua.
    public static ItemBase? Materialize(ItemDto dto, TrackerState? state)
    {
        return dto switch
        {
            ToggleItemDto toggle => CreateToggle(toggle, state),
            StaticItemDto staticItem => CreateStatic(staticItem, state),
            ConsumableItemDto consumable => CreateConsumable(consumable, state),
            ProgressiveItemDto progressive => CreateProgressive(progressive, state),
            ProgressiveToggleItemDto progressiveToggle => CreateProgressiveToggle(progressiveToggle, state),
            ToggleBadgedItemDto toggleBadged => CreateToggleBadged(toggleBadged, state),
            CompositeToggleItemDto composite => CreateComposite(composite, state),
            SectionChestsItemDto sectionChests => CreateSectionChests(sectionChests, state),
            BlankItemDto blank => Initialize(new BlankItem(), blank, state, capturable: blank.Capturable ?? true),
            CustomItemDto => null,
            _ => throw new ArgumentOutOfRangeException(nameof(dto), dto.GetType().Name, "Unknown item DTO."),
        };
    }

    static T Initialize<T>(T item, ItemDto dto, TrackerState? state, bool capturable) where T : ItemBase
    {
        item.OwnerState = state;
        item.Name = dto.Name;
        item.Capturable = capturable;
        item.MaskInput = dto.MaskInput ?? false;
        item.IgnoreUserInput = dto.IgnoreUserInput ?? false;
        item.DisabledImageFilterSpec = dto.DisabledImageFilter;
        item.PhoneticSubstitutes = dto.PhoneticSubstitutes?
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .ToArray();
        return item;
    }

    static ToggleItem CreateToggle(ToggleItemDto dto, TrackerState? state)
    {
        ToggleItem item = Initialize(new ToggleItem(), dto, state, dto.Capturable ?? true);

        ImageReference? activeIcon = ResolveImage(state, dto.Img, dto.ImgMods);
        string disabledModifiers = dto.DisabledImgMods ?? dto.DisabledImgSpec ?? item.DisabledImageFilterSpec;
        ImageReference? inactiveIcon = ResolveImage(state, dto.DisabledImg, disabledModifiers)
            ?? ImageReference.FromImageReference(activeIcon, disabledModifiers);

        item.InitializePack(
            activeIcon,
            inactiveIcon,
            dto.Codes,
            dto.Consume,
            dto.Loop ?? false,
            dto.InitialActiveState ?? false);
        return item;
    }

    static StaticItem CreateStatic(StaticItemDto dto, TrackerState? state)
    {
        StaticItem item = Initialize(new StaticItem(), dto, state, dto.Capturable ?? false);
        item.InitializePack(ResolveImage(state, dto.Img, dto.ImgMods), dto.Codes);
        return item;
    }

    static ConsumableItem CreateConsumable(ConsumableItemDto dto, TrackerState? state)
    {
        ConsumableItem item = Initialize(new ConsumableItem(), dto, state, dto.Capturable ?? true);

        ImageReference? fullIcon = ResolveImage(state, dto.Img, dto.ImgMods);
        string disabledModifiers = dto.DisabledImgMods ?? item.DisabledImageFilterSpec;
        ImageReference? emptyIcon = ResolveImage(state, dto.DisabledImg, disabledModifiers)
            ?? ImageReference.FromImageReference(fullIcon, disabledModifiers);

        item.InitializePack(
            fullIcon,
            emptyIcon,
            dto.Codes,
            dto.MaxQuantity ?? int.MaxValue,
            dto.MinQuantity ?? 0,
            dto.InitialQuantity ?? 0,
            dto.Increment ?? 1,
            dto.SwapActions ?? false,
            dto.DisplayAsFractionOfMax ?? false);
        return item;
    }

    static ProgressiveItem CreateProgressive(ProgressiveItemDto dto, TrackerState? state)
    {
        ProgressiveItem item = Initialize(new ProgressiveItem(), dto, state, dto.Capturable ?? true);
        bool allowDisabled = dto.AllowDisabled ?? true;
        item.InitializePack(dto.Loop ?? false, dto.DisabledImgMods);

        string inheritedCodes = "";
        foreach (ItemStageDto stageDto in dto.Stages ?? [])
        {
            ImageReference? icon = ResolveImage(state, stageDto.Img, stageDto.ImgMods);
            if (!(stageDto.InheritCodes ?? true))
                inheritedCodes = "";

            if (icon == null)
                continue;

            var stage = new ProgressiveItem.Stage { Icon = icon };
            if (!string.IsNullOrWhiteSpace(stageDto.Codes))
                inheritedCodes = $"{inheritedCodes},{stageDto.Codes}";
            if (!string.IsNullOrWhiteSpace(inheritedCodes))
                stage.AddCodes(inheritedCodes);

            item.AddStage(stage, allowDisabled);
        }

        int initialStage = dto.InitialStageIdx ?? -1;
        if (initialStage >= 0 && item.StageCount > 0)
        {
            int disabledStageOffset = allowDisabled ? 1 : 0;
            item.CurrentStage = (initialStage + disabledStageOffset) % item.StageCount;
        }
        return item;
    }

    static ProgressiveToggleItem CreateProgressiveToggle(ProgressiveToggleItemDto dto, TrackerState? state)
    {
        ProgressiveToggleItem item = Initialize(new ProgressiveToggleItem(), dto, state, dto.Capturable ?? true);
        item.SwapActions = dto.SwapActions ?? false;

        uint stageIndex = 0;
        foreach (ItemStageDto stageDto in dto.Stages ?? [])
        {
            ImageReference? icon = ResolveImage(state, stageDto.Img, stageDto.ImgMods);
            ImageReference? disabledIcon = ResolveImage(
                state,
                stageDto.DisabledImg,
                stageDto.DisabledImgMods ?? item.DisabledImageFilterSpec);

            if (icon == null)
                continue;

            var stage = new ProgressiveToggleItem.Stage { Icon = icon };
            if (!string.IsNullOrWhiteSpace(stageDto.Codes))
                stage.AddCodes(stageDto.Codes);
            if (!string.IsNullOrWhiteSpace(stageDto.SecondaryCodes))
                stage.PrivateCodes.AddCodes(stageDto.SecondaryCodes);

            item.AddStage(stageIndex++, stage, disabledIcon);
        }

        if (item.StageCount == 0)
            return item;

        uint initialStage = dto.InitialStageIdx is >= 0 ? (uint)dto.InitialStageIdx.Value : 0;
        item.CurrentStage = initialStage % item.StageCount;
        item.Active = dto.InitialActiveState ?? false;
        return item;
    }

    static ToggleBadgedItem CreateToggleBadged(ToggleBadgedItemDto dto, TrackerState? state)
    {
        ToggleBadgedItem item = Initialize(new ToggleBadgedItem(), dto, state, dto.Capturable ?? true);
        string disabledModifiers = dto.DisabledImgMods ?? dto.DisabledImgSpec ?? item.DisabledImageFilterSpec;
        item.InitializePack(
            state?.Items.FindProvidingItemForCode(dto.BaseItem),
            ResolveImage(state, dto.Img, dto.ImgMods),
            ResolveImage(state, dto.DisabledImg, disabledModifiers),
            dto.Codes,
            dto.InitialActiveState ?? false);
        return item;
    }

    static CompositeToggleItem CreateComposite(CompositeToggleItemDto dto, TrackerState? state)
    {
        CompositeToggleItem item = Initialize(new CompositeToggleItem(), dto, state, capturable: false);

        var icons = new Dictionary<KeyValuePair<bool, bool>, ImageReference>();
        foreach (CompositeToggleImageDto imageDto in dto.Images ?? [])
        {
            ImageReference? icon = ResolveImage(state, imageDto.Img, imageDto.ImgMods);
            if (icon != null)
            {
                icons[new KeyValuePair<bool, bool>(imageDto.Left ?? false, imageDto.Right ?? false)] = icon;
            }
        }

        item.InitializePack(
            dto.Codes,
            state?.Items.FindProvidingItemForCode(dto.ItemLeft) as ToggleItem,
            state?.Items.FindProvidingItemForCode(dto.ItemRight) as ToggleItem,
            icons);
        return item;
    }

    static SectionChestsProxyItem CreateSectionChests(SectionChestsItemDto dto, TrackerState? state)
    {
        SectionChestsProxyItem item = Initialize(new SectionChestsProxyItem(), dto, state, dto.Capturable ?? true);
        item.InitializePack(dto.Codes, ResolveSection(state, dto.Section));
        return item;
    }

    static ImageReference? ResolveImage(TrackerState? state, string? path, string? modifiers)
        => ImageReference.FromPackRelativePath(state?.PackageInstance, path, modifiers);

    static Section? ResolveSection(TrackerState? state, string? code)
        => state != null && !string.IsNullOrWhiteSpace(code)
            ? state.FindObjectForCode(code) as Section
            : null;
}
