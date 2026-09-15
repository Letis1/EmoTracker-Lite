#nullable enable
using EmoTracker.Core.Services;
using EmoTracker.Data;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Media;

namespace EmoTracker.UI;

public sealed class SectionCopy(Section model) : CopyBase
{
    AccessibilityLevel _accessibilityLevel;
    bool _alwaysAllowChestManipulation;
    uint _availableChestCount;
    bool _captureItem;
    ItemCopy? _capturedItem;
    uint _chestCount;
    bool _clearAsGroup;
    ImageReference? _closedChestImage;
    ITrackableItem? _gateItem;
    ITrackableItem? _hostedItem;
    string? _itemCaptureLayout;
    string? _name;
    ImageReference? _openChestImage;
    ImageReference? _thumbnail;
    ImageReference? _unavailableClosedChestImage;
    ImageReference? _unavailableOpenChestImage;
    bool _visible;

    public Section Model { get; } = model;

    public string? Name => _name;

    public ImageReference? Thumbnail => _thumbnail;

    public bool Visible => _visible;

    public AccessibilityLevel AccessibilityLevel => _accessibilityLevel;

    public ITrackableItem? GateItem => _gateItem;

    public ITrackableItem? HostedItem => _hostedItem;

    public ItemCopy? CapturedItem => _capturedItem;

    public bool CaptureItem => _captureItem;

    public string? ItemCaptureLayout => _itemCaptureLayout;

    public uint ChestCount => _chestCount;

    public uint AvailableChestCount
    {
        get => _availableChestCount;
        // The copy changes when the next batch confirms the model's value.
        set => TrackerDispatch.Post(() => Model.AvailableChestCount = value);
    }

    public bool ClearAsGroup => _clearAsGroup;

    public bool AlwaysAllowChestManipulation => _alwaysAllowChestManipulation;

    public ImageReference? OpenChestImage => _openChestImage;

    public ImageReference? ClosedChestImage => _closedChestImage;

    public ImageReference? UnavailableOpenChestImage => _unavailableOpenChestImage;

    public ImageReference? UnavailableClosedChestImage => _unavailableClosedChestImage;

    internal void Apply(SectionSnapshot snapshot, TrackerCopies copies)
    {
        ItemCopy? capturedItem = snapshot.CapturedItem == null ? null : copies.Item(snapshot.CapturedItem);

        Set(ref _name, snapshot.Name, nameof(Name));
        Set(ref _thumbnail, snapshot.Thumbnail, nameof(Thumbnail));
        Set(ref _visible, snapshot.Visible, nameof(Visible));
        Set(ref _accessibilityLevel, snapshot.AccessibilityLevel, nameof(AccessibilityLevel));
        Set(ref _gateItem, snapshot.GateItem, nameof(GateItem));
        Set(ref _hostedItem, snapshot.HostedItem, nameof(HostedItem));
        Set(ref _capturedItem, capturedItem, nameof(CapturedItem));
        Set(ref _captureItem, snapshot.CaptureItem, nameof(CaptureItem));
        Set(ref _itemCaptureLayout, snapshot.ItemCaptureLayout, nameof(ItemCaptureLayout));
        Set(ref _chestCount, snapshot.ChestCount, nameof(ChestCount));
        Set(ref _availableChestCount, snapshot.AvailableChestCount, nameof(AvailableChestCount));
        Set(ref _clearAsGroup, snapshot.ClearAsGroup, nameof(ClearAsGroup));
        Set(ref _alwaysAllowChestManipulation, snapshot.AlwaysAllowChestManipulation, nameof(AlwaysAllowChestManipulation));
        Set(ref _openChestImage, snapshot.OpenChestImage, nameof(OpenChestImage));
        Set(ref _closedChestImage, snapshot.ClosedChestImage, nameof(ClosedChestImage));
        Set(ref _unavailableOpenChestImage, snapshot.UnavailableOpenChestImage, nameof(UnavailableOpenChestImage));
        Set(ref _unavailableClosedChestImage, snapshot.UnavailableClosedChestImage, nameof(UnavailableClosedChestImage));
    }
}
