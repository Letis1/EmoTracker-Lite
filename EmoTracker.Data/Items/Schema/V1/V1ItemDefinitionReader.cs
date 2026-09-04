#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EmoTracker.Data.Items.Definitions;

namespace EmoTracker.Data.Items.Schema.V1;

internal static class V1ItemDefinitionReader
{
    public static IReadOnlyList<ItemDefinition> Read(Stream stream)
    {
        return V1ItemSchema.ParseItemList(stream)
            .Select(Normalize)
            .OfType<ItemDefinition>()
            .ToArray();
    }

    internal static ItemDefinition? Normalize(ItemDto dto)
    {
        ItemCommonDefinition common = NormalizeCommon(dto);

        return dto switch
        {
            ToggleItemDto item => new ToggleItemDefinition(
                common,
                item.Img,
                item.ImgMods,
                item.DisabledImg,
                item.DisabledImgMods ?? item.DisabledImgSpec,
                item.Codes,
                item.Consume,
                item.Loop ?? false,
                item.InitialActiveState ?? false),
            StaticItemDto item => new StaticItemDefinition(
                common,
                item.Img,
                item.ImgMods,
                item.Codes),
            ConsumableItemDto item => new ConsumableItemDefinition(
                common,
                item.Img,
                item.ImgMods,
                item.DisabledImg,
                item.DisabledImgMods,
                item.Codes,
                item.MaxQuantity ?? int.MaxValue,
                item.MinQuantity ?? 0,
                item.InitialQuantity ?? 0,
                item.Increment ?? 1,
                item.SwapActions ?? false,
                item.DisplayAsFractionOfMax ?? false),
            ProgressiveItemDto item => new ProgressiveItemDefinition(
                common,
                item.Loop ?? false,
                item.AllowDisabled ?? true,
                item.DisabledImgMods,
                item.InitialStageIdx ?? -1,
                (item.Stages ?? []).Select(stage => new ProgressiveStageDefinition(
                    stage.Img,
                    stage.ImgMods,
                    stage.Codes,
                    stage.InheritCodes ?? true)).ToArray()),
            ProgressiveToggleItemDto item => new ProgressiveToggleItemDefinition(
                common,
                item.SwapActions ?? false,
                item.InitialActiveState ?? false,
                item.InitialStageIdx is >= 0 ? (uint)item.InitialStageIdx.Value : 0,
                (item.Stages ?? []).Select(stage => new ProgressiveToggleStageDefinition(
                    stage.Img,
                    stage.ImgMods,
                    stage.DisabledImg,
                    stage.DisabledImgMods,
                    stage.Codes,
                    stage.SecondaryCodes)).ToArray()),
            ToggleBadgedItemDto item => new ToggleBadgedItemDefinition(
                common,
                item.BaseItem,
                item.Img,
                item.ImgMods,
                item.DisabledImg,
                item.DisabledImgMods ?? item.DisabledImgSpec,
                item.Codes,
                item.InitialActiveState ?? false),
            CompositeToggleItemDto item => new CompositeToggleItemDefinition(
                common,
                item.Codes,
                item.ItemLeft,
                item.ItemRight,
                (item.Images ?? []).Select(image => new CompositeToggleImageDefinition(
                    image.Img,
                    image.ImgMods,
                    image.Left ?? false,
                    image.Right ?? false)).ToArray()),
            SectionChestsItemDto item => new SectionChestsItemDefinition(
                common,
                item.Codes,
                item.Section),
            BlankItemDto => new BlankItemDefinition(common),
            CustomItemDto => null,
            _ => throw new ArgumentOutOfRangeException(nameof(dto), dto.GetType().Name, "Unknown v1 item DTO."),
        };
    }

    static ItemCommonDefinition NormalizeCommon(ItemDto dto)
    {
        bool capturable = dto switch
        {
            CompositeToggleItemDto => false,
            StaticItemDto => dto.Capturable ?? false,
            _ => dto.Capturable ?? true,
        };

        return new ItemCommonDefinition(
            dto.Name,
            capturable,
            dto.MaskInput ?? false,
            dto.IgnoreUserInput ?? false,
            dto.DisabledImageFilter,
            dto.PhoneticSubstitutes?
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .ToArray());
    }
}
