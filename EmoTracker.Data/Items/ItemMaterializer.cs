#nullable enable
using System;
using System.Collections.Generic;
using EmoTracker.Data.Items.Definitions;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Media;
using EmoTracker.Data.Sessions;

namespace EmoTracker.Data.Items;

internal static class ItemMaterializer
{
    public static ItemBase Materialize(ItemDefinition definition, TrackerState? state)
    {
        ItemBase item = definition switch
        {
            ToggleItemDefinition => new ToggleItem(),
            StaticItemDefinition => new StaticItem(),
            ConsumableItemDefinition => new ConsumableItem(),
            ProgressiveItemDefinition => new ProgressiveItem(),
            ProgressiveToggleItemDefinition => new ProgressiveToggleItem(),
            ToggleBadgedItemDefinition => new ToggleBadgedItem(),
            CompositeToggleItemDefinition => new CompositeToggleItem(),
            SectionChestsItemDefinition => new SectionChestsProxyItem(),
            BlankItemDefinition => new BlankItem(),
            _ => throw new ArgumentOutOfRangeException(
                nameof(definition), definition.GetType().Name, "Unknown item definition."),
        };

        InitializeCommon(item, definition.Common, state);

        switch (definition)
        {
            case ToggleItemDefinition toggle:
                InitializeToggle((ToggleItem)item, toggle, state);
                break;
            case StaticItemDefinition staticItem:
                ((StaticItem)item).InitializePack(
                    ResolveImage(state, staticItem.Image, staticItem.ImageModifiers),
                    staticItem.Codes);
                break;
            case ConsumableItemDefinition consumable:
                InitializeConsumable((ConsumableItem)item, consumable, state);
                break;
            case ProgressiveItemDefinition progressive:
                InitializeProgressive((ProgressiveItem)item, progressive, state);
                break;
            case ProgressiveToggleItemDefinition progressiveToggle:
                InitializeProgressiveToggle((ProgressiveToggleItem)item, progressiveToggle, state);
                break;
            case ToggleBadgedItemDefinition toggleBadged:
                InitializeToggleBadged((ToggleBadgedItem)item, toggleBadged, state);
                break;
            case CompositeToggleItemDefinition composite:
                InitializeComposite((CompositeToggleItem)item, composite, state);
                break;
            case SectionChestsItemDefinition sectionChests:
                ((SectionChestsProxyItem)item).InitializePack(
                    sectionChests.Codes,
                    ResolveSection(state, sectionChests.SectionCode));
                break;
            case BlankItemDefinition:
                break;
        }

        return item;
    }

    static void InitializeCommon(ItemBase item, ItemCommonDefinition common, TrackerState? state)
    {
        item.OwnerState = state;
        item.Name = common.Name;
        item.Capturable = common.Capturable;
        item.MaskInput = common.MaskInput;
        item.IgnoreUserInput = common.IgnoreUserInput;
        item.DisabledImageFilterSpec = common.DisabledImageFilter;
        item.PhoneticSubstitutes = common.PhoneticSubstitutes;
    }

    static void InitializeToggle(ToggleItem item, ToggleItemDefinition definition, TrackerState? state)
    {
        ImageReference? activeIcon = ResolveImage(state, definition.Image, definition.ImageModifiers);
        string disabledModifiers = definition.DisabledImageModifiers ?? item.DisabledImageFilterSpec;
        ImageReference? inactiveIcon = ResolveImage(state, definition.DisabledImage, disabledModifiers)
            ?? ImageReference.FromImageReference(activeIcon, disabledModifiers);

        item.InitializePack(
            activeIcon,
            inactiveIcon,
            definition.Codes,
            definition.ConsumedCode,
            definition.Loop,
            definition.InitiallyActive);
    }

    static void InitializeConsumable(
        ConsumableItem item,
        ConsumableItemDefinition definition,
        TrackerState? state)
    {
        ImageReference? fullIcon = ResolveImage(state, definition.Image, definition.ImageModifiers);
        string disabledModifiers = definition.DisabledImageModifiers ?? item.DisabledImageFilterSpec;
        ImageReference? emptyIcon = ResolveImage(state, definition.DisabledImage, disabledModifiers)
            ?? ImageReference.FromImageReference(fullIcon, disabledModifiers);

        item.InitializePack(
            fullIcon,
            emptyIcon,
            definition.Codes,
            definition.MaximumQuantity,
            definition.MinimumQuantity,
            definition.InitialQuantity,
            definition.Increment,
            definition.SwapActions,
            definition.DisplayAsFractionOfMaximum);
    }

    static void InitializeProgressive(
        ProgressiveItem item,
        ProgressiveItemDefinition definition,
        TrackerState? state)
    {
        item.InitializePack(definition.Loop, definition.DisabledImageModifiers);

        string inheritedCodes = "";
        foreach (ProgressiveStageDefinition stageDefinition in definition.Stages)
        {
            ImageReference? icon = ResolveImage(state, stageDefinition.Image, stageDefinition.ImageModifiers);
            if (!stageDefinition.InheritCodes)
                inheritedCodes = "";

            if (icon == null)
                continue;

            var stage = new ProgressiveItem.Stage { Icon = icon };
            if (!string.IsNullOrWhiteSpace(stageDefinition.Codes))
                inheritedCodes = $"{inheritedCodes},{stageDefinition.Codes}";
            if (!string.IsNullOrWhiteSpace(inheritedCodes))
                stage.AddCodes(inheritedCodes);

            item.AddStage(stage, definition.AllowDisabled);
        }

        if (definition.InitialStageIndex >= 0 && item.StageCount > 0)
        {
            int disabledStageOffset = definition.AllowDisabled ? 1 : 0;
            item.CurrentStage = (definition.InitialStageIndex + disabledStageOffset) % item.StageCount;
        }
    }

    static void InitializeProgressiveToggle(
        ProgressiveToggleItem item,
        ProgressiveToggleItemDefinition definition,
        TrackerState? state)
    {
        item.SwapActions = definition.SwapActions;

        uint stageIndex = 0;
        foreach (ProgressiveToggleStageDefinition stageDefinition in definition.Stages)
        {
            ImageReference? icon = ResolveImage(state, stageDefinition.Image, stageDefinition.ImageModifiers);
            ImageReference? disabledIcon = ResolveImage(
                state,
                stageDefinition.DisabledImage,
                stageDefinition.DisabledImageModifiers ?? item.DisabledImageFilterSpec);

            if (icon == null)
                continue;

            var stage = new ProgressiveToggleItem.Stage { Icon = icon };
            if (!string.IsNullOrWhiteSpace(stageDefinition.Codes))
                stage.AddCodes(stageDefinition.Codes);
            if (!string.IsNullOrWhiteSpace(stageDefinition.SecondaryCodes))
                stage.PrivateCodes.AddCodes(stageDefinition.SecondaryCodes);

            item.AddStage(stageIndex++, stage, disabledIcon);
        }

        if (item.StageCount == 0)
            return;

        item.CurrentStage = definition.InitialStageIndex % item.StageCount;
        item.Active = definition.InitiallyActive;
    }

    static void InitializeToggleBadged(
        ToggleBadgedItem item,
        ToggleBadgedItemDefinition definition,
        TrackerState? state)
    {
        string disabledModifiers = definition.DisabledImageModifiers ?? item.DisabledImageFilterSpec;
        item.InitializePack(
            state?.Items.FindProvidingItemForCode(definition.BaseItemCode),
            ResolveImage(state, definition.Image, definition.ImageModifiers),
            ResolveImage(state, definition.DisabledImage, disabledModifiers),
            definition.Codes,
            definition.InitiallyActive);
    }

    static void InitializeComposite(
        CompositeToggleItem item,
        CompositeToggleItemDefinition definition,
        TrackerState? state)
    {
        var icons = new Dictionary<KeyValuePair<bool, bool>, ImageReference>();
        foreach (CompositeToggleImageDefinition imageDefinition in definition.Images)
        {
            ImageReference? icon = ResolveImage(state, imageDefinition.Image, imageDefinition.ImageModifiers);
            if (icon != null)
            {
                icons[new KeyValuePair<bool, bool>(imageDefinition.Left, imageDefinition.Right)] = icon;
            }
        }

        item.InitializePack(
            definition.Codes,
            state?.Items.FindProvidingItemForCode(definition.LeftItemCode) as ToggleItem,
            state?.Items.FindProvidingItemForCode(definition.RightItemCode) as ToggleItem,
            icons);
    }

    static ImageReference? ResolveImage(TrackerState? state, string? path, string? modifiers)
        => ImageReference.FromPackRelativePath(state?.PackageInstance, path, modifiers);

    static Section? ResolveSection(TrackerState? state, string? code)
        => state != null && !string.IsNullOrWhiteSpace(code)
            ? state.FindObjectForCode(code) as Section
            : null;
}
