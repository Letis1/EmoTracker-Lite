#nullable enable
using EmoTracker.Data.Locations;
using EmoTracker.UI.Requests;
using System.Collections.Generic;
using System.Linq;

namespace EmoTracker.UI.Copies;

public sealed class LocationCopy(Location model) : CopyBase
{
    AccessibilityLevel _accessibilityLevel;
    IReadOnlyList<BadgeSnapshot> _badgeItems = [];
    string? _color;
    bool _hasAvailableItems;
    bool _hasVisibleSections;
    string? _name;
    bool _notesEmpty = true;
    NoteTakingSiteCopy? _noteTakingSite;
    bool _pinned;
    IReadOnlyList<SectionCopy> _sections = [];
    string? _shortName;

    public Location Model { get; } = model;

    public NoteTakingSiteCopy? NoteTakingSite => _noteTakingSite;

    public string? Name => _name;

    public string? ShortName => _shortName;

    public string? Color => _color;

    public bool Pinned
    {
        get => _pinned;
        // The copy changes when the next batch confirms the model's value.
        set
        {
            var description = value ? $"Pinning {Name}" : $"Unpinning {Name}";
            TrackerRequests.Submit(description, Model, () => Model.Pinned = value);
        }
    }

    public AccessibilityLevel AccessibilityLevel => _accessibilityLevel;

    public bool HasVisibleSections => _hasVisibleSections;

    public bool HasAvailableItems => _hasAvailableItems;

    public IReadOnlyList<SectionCopy> Sections => _sections;

    public IReadOnlyList<BadgeSnapshot> BadgeItems => _badgeItems;

    public bool NotesEmpty => _notesEmpty;

    public void ClearAll()
    {
        TrackerRequests.Submit($"Clearing {Name}", Model, () =>
        {
            Model.FullClearAllPossible();
            Model.ModifiedByUser = true;
        });
    }

    internal void Apply(LocationSnapshot snapshot, TrackerCopies copies)
    {
        Set(ref _name, snapshot.Name, nameof(Name));
        Set(ref _shortName, snapshot.ShortName, nameof(ShortName));
        Set(ref _color, snapshot.Color, nameof(Color));
        Set(ref _pinned, snapshot.Pinned, nameof(Pinned));
        Set(ref _accessibilityLevel, snapshot.AccessibilityLevel, nameof(AccessibilityLevel));
        Set(ref _hasVisibleSections, snapshot.HasVisibleSections, nameof(HasVisibleSections));
        Set(ref _hasAvailableItems, snapshot.HasAvailableItems, nameof(HasAvailableItems));
        SetList(ref _sections, [.. snapshot.Sections.Select(copies.Section)], nameof(Sections));
        SetList(ref _badgeItems, snapshot.Badges, nameof(BadgeItems));
        Set(ref _notesEmpty, snapshot.NotesEmpty, nameof(NotesEmpty));
        Set(ref _noteTakingSite, copies.NoteSite(snapshot.NoteTakingSite), nameof(NoteTakingSite));
    }
}
