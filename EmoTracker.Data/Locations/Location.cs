using EmoTracker.Core;
using EmoTracker.Data.Abstracts;
using EmoTracker.Data.Media;
using EmoTracker.Data.Notes;
using EmoTracker.Data.Sessions;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;

namespace EmoTracker.Data.Locations;

public class Location : LocationVisualProperties
{
    public const string DefaultBadgeKey = "";

    static AccessibilityLevel Min(AccessibilityLevel a, AccessibilityLevel b)
    {
        return (a < b) ? a : b;
    }

    static AccessibilityLevel Max(AccessibilityLevel a, AccessibilityLevel b)
    {
        return (a > b) ? a : b;
    }

    readonly ObservableCollection<Location> _children = [];
    readonly ObservableCollection<Section> _sections = [];

    public Location()
    {
        Badges.CollectionChanged += Badges_CollectionChanged;
        NoteTakingSite = new NoteTakingSite();
        NoteTakingSite.Owner = this;
    }

    public Location(TrackerState state)
    {
        Badges.CollectionChanged += Badges_CollectionChanged;
        OwnerState = state;
        NoteTakingSite = new NoteTakingSite();
        NoteTakingSite.Owner = this;
    }

    public string Name
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnNameChanged();
            }
        }
    }

    void OnNameChanged()
    {
        NotifyPropertyChanged("ShortName");
    }

    string ShortNameRaw
    {
        get;
        set => SetProperty(ref field, value);
    }

    public string ShortName
    {
        get
        {
            var raw = ShortNameRaw;
            return raw != null ? raw : Name;
        }

        set => ShortNameRaw = value;
    }

    public bool ModifiedByUser
    {
        get;
        set => SetProperty(ref field, value);
    }

    string ColorRaw
    {
        get;
        set => SetProperty(ref field, value);
    }

    public string Color
    {
        get
        {
            var raw = ColorRaw;
            if (raw != null) { return raw; }

            var parent = Parent;
            return parent != null ? parent.Color : null;
        }
        set
        {
            ColorRaw = value;
            NotifyPropertyChanged();
        }
    }

    internal string ItemCaptureLayout { get; set; }

    internal string ResolveItemCaptureLayout()
    {
        for (var location = this; location != null; location = location.Parent)
        {
            if (!string.IsNullOrWhiteSpace(location.ItemCaptureLayout)) { return location.ItemCaptureLayout; }
        }

        return OwnerState?.DefaultItemCaptureLayout;
    }

    public ImageReference Thumbnail
    {
        get;
        set => SetProperty(ref field, value);
    }

    public bool HasAvailableItems
    {
        get;
        set => SetProperty(ref field, value);
    }

    public bool HasVisibleSections
    {
        get;
        set => SetProperty(ref field, value);
    }

    public bool Pinned
    {
        get;
        set
        {
            field = value;
            NotifyPropertyChanged();
            var locDb = OwnerState?.Locations;
            if (value)
            {
                locDb?.PinLocation(this);
            }
            else
            {
                locDb?.UnpinLocation(this);
            }
        }
    }

    public Location Parent
    {
        get;
        set
        {
            if (ReferenceEquals(field, value)) { return; }

            NotifyPropertyChanging();
            field = value;
            VisualParent = value;
            NotifyPropertyChanged();
        }
    }

    public IEnumerable<Location> Children => _children;

    public IEnumerable<Section> Sections => _sections;

    public bool HasLocalItems => _sections.Count > 0;

    public Section FindSection(string name)
    {
        foreach (var s in Sections)
        {
            if (name.Equals(s.Name, StringComparison.OrdinalIgnoreCase)) { return s; }
        }

        return null;
    }

    public bool AddChild(Location child)
    {
        if (child != null && !_children.Contains(child))
        {
            _children.Add(child);
            return true;
        }

        return false;
    }

    public bool AddSection(Section section)
    {
        if (section != null && !_sections.Contains(section))
        {
            _sections.Add(section);
            return true;
        }

        return false;
    }

    public AccessibilityRuleSet AccessibilityRules { get; } = new AccessibilityRuleSet();

    public AccessibilityLevel BaseAccessibilityLevel { get; private set; } = AccessibilityLevel.None;
    public AccessibilityLevel AccessibilityLevel { get; private set; } = AccessibilityLevel.None;

    public uint AvailableItemCount
    {
        get
        {
            uint count = 0;
            foreach (var s in Sections)
            {
                count += s.AvailableChestCount;

                if (s.HostedItem != null && 0 == s.HostedItem.ProvidesCode(s.HostedItemCode))
                {
                    ++count;
                }
            }

            return count;
        }
    }

    public void FullClearAllPossible()
    {
        var numClearedSections = 0;
        foreach (var s in Sections)
        {
            var alwaysAllow = OwnerState?.Settings?.AlwaysAllowClearing
                              ?? ApplicationSettings.Instance.AlwaysAllowClearing;
            if (AlwaysAllowChestManipulation || s.AccessibilityLevel >= AccessibilityLevel.Unlockable || alwaysAllow)
            {
                if (s.Visible)
                {
                    s.HostedItem?.AdvanceToCode(s.HostedItemCode);

                    s.AvailableChestCount = 0;

                    if (s.CapturedItem != null && s.CaptureBadge)
                    {
                        s.CapturedItem = null;
                    }

                    ++numClearedSections;
                }
            }
        }

        if (numClearedSections >= Sections.Count() && AutoUnpinOnClear)
        {
            Pinned = false;
        }
    }

    public void AutoUnpinIfAppropriate()
    {
        if (!AutoUnpinOnClear) { return; }

        if (!Pinned) { return; }

        foreach (var section in Sections)
        {
            if (section.Visible && section.HasUnclaimedItems) { return; }
        }

        Pinned = false;
    }

    public void RefreshAccessibility()
    {
        var prevBaseAccessibility = BaseAccessibilityLevel;
        var prevAccessibility = AccessibilityLevel;

        var ruleState = OwnerState;
        BaseAccessibilityLevel = AccessibilityRules.GetAccessibility(ruleState);
        if (Parent != null)
        {
            BaseAccessibilityLevel = Min(BaseAccessibilityLevel, Parent.BaseAccessibilityLevel);
        }

        var localAccessibility = AccessibilityLevel.None;
        var localMinCompletableAccessibility = AccessibilityLevel.Normal;
        HasAvailableItems = false;
        HasVisibleSections = false;

        if (_sections.Count > 0)
        {
            Dictionary<string, uint> aggregateGateRequirements = [];
            HashSet<IConsumingItem> processedGateItems = [];

            var numAccessibleSections = 0;
            var numAccessibleSectionsWithItems = 0;
            var numAccessibleSectionsWithInspectableItems = 0;
            var numSectionsWithItems = 0;
            uint numAccessibleItems = 0;
            uint numInspectableItems = 0;

            foreach (var section in Sections)
            {
                section.RefreshAccessibility();

                if (section.Visible)
                {
                    HasVisibleSections = true;
                }
                else
                {
                    continue;
                }

                if (section.HasUnclaimedItems)
                {
                    ++numSectionsWithItems;

                    if (section.AccessibilityLevel >= AccessibilityLevel.SequenceBreak)
                    {
                        localMinCompletableAccessibility =
                            Min(localMinCompletableAccessibility, section.AccessibilityLevel);
                    }

                    if (section.AccessibilityLevel >= AccessibilityLevel.Unlockable)
                    {
                        localAccessibility = Max(localAccessibility, section.AccessibilityLevel);

                        ++numAccessibleSections;

                        if (section.HasUnclaimedItems)
                        {
                            ++numAccessibleSectionsWithItems;

                            if (section.AccessibilityLevel == AccessibilityLevel.Inspect)
                            {
                                ++numAccessibleSectionsWithInspectableItems;
                                numInspectableItems += section.AvailableChestCount;
                            }
                        }

                        numAccessibleItems += section.AvailableChestCount;

                        if (section.HostedItem != null && 0 == section.HostedItem.ProvidesCode(section.HostedItemCode))
                        {
                            ++numAccessibleItems;
                        }

                        if (section.AccessibilityLevel == AccessibilityLevel.Unlockable)
                        {
                            var consumer = section.GateItem as IConsumingItem;
                            if (consumer != null)
                            {
                                if (!processedGateItems.Contains(consumer))
                                {
                                    if (consumer.GetPotentialConsumedItem(out var code, out var count))
                                    {
                                        if (count > 0 && !string.IsNullOrWhiteSpace(code))
                                        {
                                            if (aggregateGateRequirements.ContainsKey(code))
                                            {
                                                aggregateGateRequirements[code] =
                                                    count + aggregateGateRequirements[code];
                                            }
                                            else
                                            {
                                                aggregateGateRequirements[code] = count;
                                            }
                                        }
                                    }

                                    processedGateItems.Add(consumer);
                                }
                            }
                        }
                    }
                }
            }

            AccessibilityLevel = BaseAccessibilityLevel;

            if (numAccessibleItems > 0)
            {
                HasAvailableItems = true;

                if (numAccessibleSectionsWithItems < numSectionsWithItems ||
                    (numInspectableItems > 0 && numInspectableItems < numAccessibleItems))
                {
                    AccessibilityLevel = AccessibilityLevel.Partial;
                }
                else if (localAccessibility >= AccessibilityLevel.SequenceBreak)
                {
                    AccessibilityLevel = localMinCompletableAccessibility;
                }
                else
                {
                    AccessibilityLevel = localAccessibility;
                }

                var itemDbForGates = OwnerState?.Items;
                if (itemDbForGates != null)
                {
                    foreach (var entry in aggregateGateRequirements)
                    {
                        AccessibilityLevel unused;
                        if (itemDbForGates.ProviderCountForCode(entry.Key, out unused) < entry.Value)
                        {
                            AccessibilityLevel = AccessibilityLevel.Partial;
                            break;
                        }
                    }
                }
            }
            else if (numSectionsWithItems > 0)
            {
                AccessibilityLevel = AccessibilityLevel.None;
            }
            else if (numSectionsWithItems == 0)
            {
                AccessibilityLevel = AccessibilityLevel.Cleared;

                if (AutoUnpinOnClear)
                {
                    Pinned = false;
                }

                if (BaseAccessibilityLevel != prevBaseAccessibility)
                {
                    var locDbForClear = OwnerState?.Locations;
                    locDbForClear?.LastClearedLocation = this;
                }
            }
        }
        else
        {
            AccessibilityLevel = BaseAccessibilityLevel;
        }

        NotifyPropertyChanged("BaseAccessibilityLevel");
        NotifyPropertyChanged("AccessibilityLevel");

        foreach (var child in Children)
        {
            child.RefreshAccessibility();
        }
    }

    public string GetPersistableSectionReference(Section section)
    {
        var idx = _sections.IndexOf(section);

        if (idx < 0)
        {
            throw new InvalidOperationException(
                "Cannot generate persistable reference for section that is not in the parent location");
        }

        return !string.IsNullOrWhiteSpace(section.Name) ? $"{idx}:{Uri.EscapeDataString(section.Name)}" : $"{idx}";
    }

    public Section ResolvePersistableSectionReference(string reference)
    {
        if (string.IsNullOrWhiteSpace(reference)) { return null; }

        var tokens = reference.Split([':'], StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length < 1) { return null; }

        var idx = -1;
        if (!int.TryParse(tokens[0], out idx) || idx < 0 || idx > (_sections.Count - 1)) { return null; }

        var section = _sections[idx];

        if (tokens.Length >= 2)
        {
            var name = Uri.UnescapeDataString(tokens[1]);

            if (!string.Equals(name, section.Name, StringComparison.OrdinalIgnoreCase)) { return null; }
        }

        return section;
    }

    public NoteTakingSite NoteTakingSite { get; }

    public ObservableDictionary<string, BadgeEntry> Badges { get; } = [];
    public ObservableCollection<BadgeEntry> BadgeItems { get; } = [];
    public bool HasBadges => Badges.Count > 0;

    public ImageReference AddBadge(string imageRef, string filterSpec = null)
    {
        try
        {
            var pi = OwnerState?.PackageInstance
                     ?? ActiveSession.Primary?.PackageInstance;
            var badge = ImageReference.FromPackRelativePath(pi, imageRef, filterSpec);
            if (badge == null) { return null; }

            Badges[DefaultBadgeKey] = new BadgeEntry(DefaultBadgeKey, badge);
            return badge;
        }
        catch
        {
            return null;
        }
    }

    public ImageReference AddBadge(ImageReference imageRef, string filter = null)
    {
        try
        {
            var badge = ImageReference.FromImageReference(imageRef, filter);
            if (badge == null) { return null; }

            Badges[DefaultBadgeKey] = new BadgeEntry(DefaultBadgeKey, badge);
            return badge;
        }
        catch
        {
            return null;
        }
    }

    public ImageReference AddBadge(string key, ImageReference imageRef, string filter = null,
        double offsetX = 0, double offsetY = 0)
    {
        try
        {
            var badge = ImageReference.FromImageReference(imageRef, filter);
            if (badge == null) { return null; }

            Badges[key] = new BadgeEntry(key, badge, offsetX, offsetY);
            return badge;
        }
        catch
        {
            return null;
        }
    }

    public void RemoveBadge(ImageReference badge)
    {
        try
        {
            if (badge == null) { return; }

            string keyToRemove = null;
            foreach (var kvp in Badges)
            {
                if (kvp.Value.Image == badge || (kvp.Value.Image != null && kvp.Value.Image.Equals(badge)))
                {
                    keyToRemove = kvp.Key;
                    break;
                }
            }

            if (keyToRemove != null)
            {
                Badges.Remove(keyToRemove);
            }
        }
        catch
        {
        }
    }

    public void RemoveBadge(string key)
    {
        try
        {
            if (key != null)
            {
                Badges.Remove(key);
            }
        }
        catch
        {
        }
    }

    public void ClearBadges()
    {
        Badges.Clear();
    }

    void SyncBadgeItems()
    {
        BadgeItems.Clear();
        foreach (var kvp in Badges)
        {
            BadgeItems.Add(kvp.Value);
        }
    }

    void Badges_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
    {
        SyncBadgeItems();
        NotifyPropertyChanged("HasBadges");
    }
}
