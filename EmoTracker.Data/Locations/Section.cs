using EmoTracker.Data.Abstracts;
using EmoTracker.Data.Media;
using EmoTracker.Data.Sessions;
using System.Collections.Generic;

namespace EmoTracker.Data.Locations;

public class Section : LocationVisualProperties
{
    static AccessibilityLevel Min(AccessibilityLevel a, AccessibilityLevel b)
    {
        return (a < b) ? a : b;
    }

    static AccessibilityLevel Max(AccessibilityLevel a, AccessibilityLevel b)
    {
        return (a > b) ? a : b;
    }

    bool _suppressCaptureClearing = false;

    public Section()
    {
        WireScriptManagerCallbacks();
    }

    public Section(TrackerState state)
    {
        WireScriptManagerCallbacks();
        OwnerState = state;
    }

    public Section(Location owner) : this()
    {
        VisualParent = owner;
        Owner = owner;
    }

    void WireScriptManagerCallbacks()
    {
        PropertyChanging += (sender, e) =>
        {
            if (e.PropertyName == nameof(CapturedItem) || e.PropertyName == nameof(AvailableChestCount))
            {
                GetScriptManager()?.InvokeStandardCallback(StandardCallback.LocationUpdating, this);
            }
        };

        PropertyChanged += (sender, e) =>
        {
            if (e.PropertyName == nameof(CapturedItem) || e.PropertyName == nameof(AvailableChestCount))
            {
                GetScriptManager()?.InvokeStandardCallback(StandardCallback.LocationUpdated, this);
            }
        };
    }

    public Location Owner { get; private set; }

    public string Name
    {
        get;
        set => SetProperty(ref field, value);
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

    public string ItemCaptureLayout
    {
        get;
        set => SetProperty(ref field, value);
    }

    public ImageReference Thumbnail
    {
        get;
        set => SetProperty(ref field, value);
    }

    public uint ChestCount
    {
        get;
        set
        {
            field = value;
            NotifyPropertyChanged();
        }
    }

    public bool ClearAsGroup
    {
        get;
        set => SetProperty(ref field, value);
    }

    public bool CaptureItem
    {
        get;
        set => SetProperty(ref field, value);
    }

    public bool CaptureBadge
    {
        get;
        set => SetProperty(ref field, value);
    }

    public double CaptureBadgeOffsetX
    {
        get;
        set => SetProperty(ref field, value);
    }

    public double CaptureBadgeOffsetY
    {
        get;
        set => SetProperty(ref field, value);
    }

    public bool ClearOnCapture
    {
        get;
        set => SetProperty(ref field, value);
    }

    public bool CapturePersist
    {
        get;
        set => SetProperty(ref field, value);
    }

    public bool ShowGateItem
    {
        get;
        set => SetProperty(ref field, value);
    }

    public ITrackableItem HostedItem
    {
        get;
        private set
        {
            if (ReferenceEquals(field, value)) { return; }

            field = value;
            NotifyPropertyChanged(nameof(HostedItem));
        }
    }

    public ITrackableItem GateItem
    {
        get;
        private set
        {
            if (ReferenceEquals(field, value)) { return; }

            field = value;
            NotifyPropertyChanged(nameof(GateItem));
            var gateLocDb = OwnerState?.Locations;
            gateLocDb?.RefreshAccessibility();
        }
    }

    public ITrackableItem CapturedItem
    {
        get;
        set
        {
            if (ReferenceEquals(field, value)) { return; }

            NotifyPropertyChanging(nameof(CapturedItem));
            field = value;
            NotifyPropertyChanged(nameof(CapturedItem));
            var locDb = OwnerState?.Locations;
            locDb?.RefreshAccessibility();

            if (CaptureBadge)
            {
                var badgeKey = "capture_" + Name;
                if (value?.PotentialIcon != null)
                {
                    Owner?.AddBadge(badgeKey, value.PotentialIcon, null, CaptureBadgeOffsetX, CaptureBadgeOffsetY);
                }
                else
                {
                    Owner?.RemoveBadge(badgeKey);
                }
            }

            if (ClearOnCapture && value != null)
            {
                _suppressCaptureClearing = true;
                try
                {
                    HostedItem?.AdvanceToCode(HostedItemCode);

                    AvailableChestCount = 0;
                }
                finally
                {
                    _suppressCaptureClearing = false;
                }
            }

            Owner?.AutoUnpinIfAppropriate();
        }
    }

    public string HostedItemCode
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnHostedItemCodeChanged();
            }
        }
    }

    void OnHostedItemCodeChanged()
    {
        var itemDb = OwnerState?.Items;
        HostedItem = itemDb?.FindProvidingItemForCode(HostedItemCode);
    }

    public string GateItemCode
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnGateItemCodeChanged();
            }
        }
    }

    void OnGateItemCodeChanged()
    {
        var itemDb = OwnerState?.Items;
        GateItem = itemDb?.FindProvidingItemForCode(GateItemCode);
    }

    public uint AvailableChestCount
    {
        get;
        set
        {
            if (value == 0 && field > 0 && CapturedItem != null && !_suppressCaptureClearing && !CapturePersist)
            {
                CapturedItem.AdvanceToCode();
                CapturedItem = null;
            }

            NotifyPropertyChanging(nameof(AvailableChestCount));
            var changed = field != value;
            field = value;
            NotifyPropertyChanged(nameof(AvailableChestCount));

            if (changed)
            {
                var locDb = OwnerState?.Locations;
                locDb?.RefreshAccessibility();
                Owner?.AutoUnpinIfAppropriate();
            }
        }
    }

    public bool HasUnclaimedItems
    {
        get
        {
            if (AvailableChestCount > 0) { return true; }

            return HostedItem != null && 0 == HostedItem.ProvidesCode(HostedItemCode);
        }
    }

    public AccessibilityRuleSet GateAccessibilityRules { get; } = new AccessibilityRuleSet();
    public AccessibilityRuleSet GateBypassRules { get; } = new AccessibilityRuleSet();
    public AccessibilityRuleSet AccessibilityRules { get; } = new AccessibilityRuleSet();
    public AccessibilityRuleSet VisibilityRules { get; } = new AccessibilityRuleSet();

    public AccessibilityLevel AccessibilityLevel { get; private set; } = AccessibilityLevel.None;
    public AccessibilityLevel GateAccessibilityLevel { get; private set; } = AccessibilityLevel.None;
    public bool Visible { get; private set; } = true;

    public void ComputeGateDependencies(Dictionary<string, uint> aggregateGateRequirements, bool isRoot = true)
    {
        if (isRoot || AccessibilityLevel == AccessibilityLevel.Unlockable)
        {
            var consumer = GateItem as IConsumingItem;
            {
                string code;
                uint count;
                if (consumer != null && consumer.GetPotentialConsumedItem(out code, out count))
                {
                    if (aggregateGateRequirements.ContainsKey(code))
                    {
                        aggregateGateRequirements[code] = count + aggregateGateRequirements[code];
                    }
                    else
                    {
                        aggregateGateRequirements[code] = count;
                    }
                }
            }
        }

        foreach (var rule in GateAccessibilityRules.Rules)
        {
            foreach (var code in rule.Codes)
            {
                var dependentSection = OwnerState?.FindObjectForCode(code.Code) as Section;
                dependentSection?.ComputeGateDependencies(aggregateGateRequirements, false);
            }
        }

        foreach (var rule in AccessibilityRules.Rules)
        {
            foreach (var code in rule.Codes)
            {
                var dependentSection = OwnerState?.FindObjectForCode(code.Code) as Section;
                dependentSection?.ComputeGateDependencies(aggregateGateRequirements, false);
            }
        }
    }

    public void RefreshAccessibility()
    {
        var owner = Owner;
        if (owner == null) { return; }

        var state = OwnerState;

        if (GateItem != null)
        {
            GateAccessibilityLevel = Min(owner.BaseAccessibilityLevel,
                GateAccessibilityRules.GetAccessibilityWithoutModifiers(state));

            if (GateItem.ProvidesCode(GateItemCode) > 0)
            {
                GateAccessibilityLevel = AccessibilityLevel.Normal;
            }
        }

        if (CapturedItem != null)
        {
            AccessibilityLevel = Min(owner.BaseAccessibilityLevel,
                AccessibilityRules.GetAccessibilityWithoutModifiers(state));
        }
        else
        {
            AccessibilityLevel = Min(owner.BaseAccessibilityLevel, AccessibilityRules.GetAccessibility(state));
        }

        if (AccessibilityLevel >= AccessibilityLevel.Inspect &&
            GateItem != null &&
            GateItem.ProvidesCode(GateItemCode) == 0)
        {
            Dictionary<string, uint> aggregateGateRequirements = [];
            ComputeGateDependencies(aggregateGateRequirements);

            var consumer = GateItem as IConsumingItem;
            string code;
            uint localCount;
            if (consumer != null && consumer.GetPotentialConsumedItem(out code, out localCount))
            {
                var count = localCount;

                if (aggregateGateRequirements.ContainsKey(code))
                {
                    count = aggregateGateRequirements[code];
                }

                var unused = AccessibilityLevel.Normal;
                var itemDb = state?.Items;
                var providedCount = itemDb != null ? itemDb.ProviderCountForCode(code, out unused) : 0u;

                var bypassLevel = (!GateBypassRules.Empty && providedCount >= (count - localCount))
                    ? GateBypassRules.GetAccessibilityWithoutModifiers(state)
                    : AccessibilityLevel.None;
                var gateLevel =
                    (providedCount >= count && GateAccessibilityLevel >= AccessibilityLevel.Unlockable)
                        ? GateAccessibilityLevel
                        : AccessibilityLevel.None;

                if (bypassLevel <= AccessibilityLevel.SequenceBreak && gateLevel >= AccessibilityLevel.SequenceBreak)
                {
                    AccessibilityLevel = AccessibilityLevel.Unlockable;
                }
                else
                {
                    AccessibilityLevel = Max(Min(bypassLevel, AccessibilityLevel), gateLevel);
                }
            }
        }

        Visible = (VisibilityRules.GetAccessibilityForVisibility(state) >= AccessibilityLevel.Normal);

        NotifyPropertyChanged("AccessibilityLevel");
        NotifyPropertyChanged("GateAccessibilityLevel");
        NotifyPropertyChanged("Visible");
    }

    internal void SetOwner(Location newOwner)
    {
        Owner = newOwner;
        VisualParent = newOwner;
    }
}
