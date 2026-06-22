using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Data.Media;
using System;
using System.Collections.Generic;

namespace EmoTracker.Data.Locations
{
    public class Section : LocationVisualProperties
    {
        private static AccessibilityLevel Min(AccessibilityLevel a, AccessibilityLevel b)
        {
            return (a < b) ? a : b;
        }

        private static AccessibilityLevel Max(AccessibilityLevel a, AccessibilityLevel b)
        {
            return (a > b) ? a : b;
        }

        private AccessibilityRuleSet mGateAccessibilityRules = new AccessibilityRuleSet();
        private AccessibilityRuleSet mGateBypassRules = new AccessibilityRuleSet();
        private AccessibilityRuleSet mAccessibilityRules = new AccessibilityRuleSet();
        private AccessibilityRuleSet mVisibilityRules = new AccessibilityRuleSet();

        private ModelReference<Location> mOwnerRef;
        private ModelReference<ITrackableItem> mHostedItemRef;
        private ModelReference<ITrackableItem> mGateItemRef;
        private ModelReference<ITrackableItem> mCapturedItemRef;

        private AccessibilityLevel mCachedAccessibility = AccessibilityLevel.None;
        private AccessibilityLevel mCachedGateAccessibility = AccessibilityLevel.None;
        private bool mbCachedVisibilty = true;

        private bool mSuppressCaptureClearing = false;

        public Section()
        {
            mOwnerRef = new ModelReference<Location>(this);
            mHostedItemRef = new ModelReference<ITrackableItem>(this);
            mGateItemRef = new ModelReference<ITrackableItem>(this);
            mCapturedItemRef = new ModelReference<ITrackableItem>(this);

            WireScriptManagerCallbacks();
        }

        public Section(EmoTracker.Core.DataModel.ITrackerStateContext state)
        {
            mOwnerRef = new ModelReference<Location>(this);
            mHostedItemRef = new ModelReference<ITrackableItem>(this);
            mGateItemRef = new ModelReference<ITrackableItem>(this);
            mCapturedItemRef = new ModelReference<ITrackableItem>(this);

            WireScriptManagerCallbacks();
            OwnerState = state;
        }

        public Section(Location owner) : this()
        {
            VisualParent = owner;
            mOwnerRef.Set(owner);
        }

        void WireScriptManagerCallbacks()
        {
            PropertyChanging += (sender, e) =>
            {
                if (e.PropertyName == nameof(CapturedItem) || e.PropertyName == nameof(AvailableChestCount))
                    this.GetScriptManager()?.InvokeStandardCallback(StandardCallback.LocationUpdating, this);
            };

            PropertyChanged += (sender, e) =>
            {
                if (e.PropertyName == nameof(CapturedItem) || e.PropertyName == nameof(AvailableChestCount))
                    this.GetScriptManager()?.InvokeStandardCallback(StandardCallback.LocationUpdated, this);
            };
        }

        public Location Owner
        {
            get { return mOwnerRef.Target; }
        }

        // -------- KVMutable scalar / string properties -----------------------

        private string _name;
        public string Name
        {
            get => _name;
            set => SetProperty(ref _name, value);
        }

        private string _shortNameRaw;
        private string ShortNameRaw
        {
            get => _shortNameRaw;
            set => SetProperty(ref _shortNameRaw, value);
        }

        public string ShortName
        {
            get
            {
                var raw = ShortNameRaw;
                if (raw != null) return raw;
                return Name;
            }
            set { ShortNameRaw = value; }
        }

        private string _itemCaptureLayout;
        public string ItemCaptureLayout
        {
            get => _itemCaptureLayout;
            set => SetProperty(ref _itemCaptureLayout, value);
        }

        private ImageReference _thumbnail;
        public ImageReference Thumbnail
        {
            get => _thumbnail;
            set => SetProperty(ref _thumbnail, value);
        }

        private uint _chestCount;
        public uint ChestCount
        {
            get => _chestCount;
            set
            {
                _chestCount = value;
                NotifyPropertyChanged();
            }
        }

        private bool _clearAsGroup;
        public bool ClearAsGroup
        {
            get => _clearAsGroup;
            set => SetProperty(ref _clearAsGroup, value);
        }

        private bool _captureItem;
        public bool CaptureItem
        {
            get => _captureItem;
            set => SetProperty(ref _captureItem, value);
        }

        private bool _captureBadge;
        public bool CaptureBadge
        {
            get => _captureBadge;
            set => SetProperty(ref _captureBadge, value);
        }

        private double _captureBadgeOffsetX;
        public double CaptureBadgeOffsetX
        {
            get => _captureBadgeOffsetX;
            set => SetProperty(ref _captureBadgeOffsetX, value);
        }

        private double _captureBadgeOffsetY;
        public double CaptureBadgeOffsetY
        {
            get => _captureBadgeOffsetY;
            set => SetProperty(ref _captureBadgeOffsetY, value);
        }

        private bool _clearOnCapture;
        public bool ClearOnCapture
        {
            get => _clearOnCapture;
            set => SetProperty(ref _clearOnCapture, value);
        }

        private bool _capturePersist;
        public bool CapturePersist
        {
            get => _capturePersist;
            set => SetProperty(ref _capturePersist, value);
        }

        private bool _showGateItem;
        public bool ShowGateItem
        {
            get => _showGateItem;
            set => SetProperty(ref _showGateItem, value);
        }

        // -------- Cross-reference Guid backing + item accessors --------------

        private Guid _hostedItemId;
        private Guid HostedItemId
        {
            get => _hostedItemId;
            set
            {
                if (_hostedItemId == value) return;
                _hostedItemId = value;
                OnHostedItemIdChanged();
            }
        }

        private Guid _gateItemId;
        private Guid GateItemId
        {
            get => _gateItemId;
            set
            {
                if (_gateItemId == value) return;
                _gateItemId = value;
                OnGateItemIdChanged();
            }
        }

        private Guid _capturedItemIdStored;

        ITrackableItem ResolveTyped(ModelReference<ITrackableItem> cache, Guid currentId)
        {
            if (cache.DefinitionId != currentId)
                cache.Set(currentId);
            return cache.Target;
        }

        public ITrackableItem HostedItem
        {
            get { return ResolveTyped(mHostedItemRef, HostedItemId); }
            private set { HostedItemId = (value as ModelTypeBase)?.DefinitionId ?? Guid.Empty; }
        }

        public ITrackableItem GateItem
        {
            get { return ResolveTyped(mGateItemRef, GateItemId); }
            private set { GateItemId = (value as ModelTypeBase)?.DefinitionId ?? Guid.Empty; }
        }

        public ITrackableItem CapturedItem
        {
            get { return ResolveTyped(mCapturedItemRef, _capturedItemIdStored); }
            set
            {
                Guid newId = (value as ModelTypeBase)?.DefinitionId ?? Guid.Empty;
                if (_capturedItemIdStored == newId) return;

                NotifyPropertyChanging(nameof(CapturedItem));
                _capturedItemIdStored = newId;
                if (mCapturedItemRef.DefinitionId != newId)
                    mCapturedItemRef.Set(newId);
                NotifyPropertyChanged(nameof(CapturedItem));
                var locDb = (this.OwnerState as Sessions.TrackerState)?.Locations;
                locDb?.RefreshAccessibility();

                if (CaptureBadge)
                {
                    string badgeKey = "capture_" + Name;
                    if (value?.PotentialIcon != null)
                        Owner?.AddBadge(badgeKey, value.PotentialIcon, null, CaptureBadgeOffsetX, CaptureBadgeOffsetY);
                    else
                        Owner?.RemoveBadge(badgeKey);
                }

                if (ClearOnCapture && value != null)
                {
                    mSuppressCaptureClearing = true;
                    try
                    {
                        if (HostedItem != null)
                            HostedItem.AdvanceToCode(HostedItemCode);
                        AvailableChestCount = 0;
                    }
                    finally
                    {
                        mSuppressCaptureClearing = false;
                    }
                }

                Owner?.AutoUnpinIfAppropriate();
            }
        }

        void OnHostedItemIdChanged()
        {
            mHostedItemRef.Set(HostedItemId);
            NotifyPropertyChanged(nameof(HostedItem));
        }

        void OnGateItemIdChanged()
        {
            mGateItemRef.Set(GateItemId);
            NotifyPropertyChanged(nameof(GateItem));
            var locDb = (this.OwnerState as Sessions.TrackerState)?.Locations;
            locDb?.RefreshAccessibility();
        }

        // -------- HostedItemCode / GateItemCode ------------------------------

        private string _hostedItemCode;
        public string HostedItemCode
        {
            get => _hostedItemCode;
            set
            {
                if (SetProperty(ref _hostedItemCode, value))
                    OnHostedItemCodeChanged();
            }
        }

        void OnHostedItemCodeChanged()
        {
            var itemDb = (this.OwnerState as Sessions.TrackerState)?.Items;
            HostedItem = itemDb?.FindProvidingItemForCode(HostedItemCode);
        }

        private string _gateItemCode;
        public string GateItemCode
        {
            get => _gateItemCode;
            set
            {
                if (SetProperty(ref _gateItemCode, value))
                    OnGateItemCodeChanged();
            }
        }

        void OnGateItemCodeChanged()
        {
            var itemDb = (this.OwnerState as Sessions.TrackerState)?.Items;
            GateItem = itemDb?.FindProvidingItemForCode(GateItemCode);
        }

        // -------- AvailableChestCount ----------------------------------------

        private uint _availableChestCount;

        public uint AvailableChestCount
        {
            get => _availableChestCount;
            set
            {
                if (value == 0 && _availableChestCount > 0 && CapturedItem != null && !mSuppressCaptureClearing && !CapturePersist)
                {
                    CapturedItem.AdvanceToCode();
                    CapturedItem = null;
                }

                NotifyPropertyChanging(nameof(AvailableChestCount));
                bool changed = _availableChestCount != value;
                _availableChestCount = value;
                NotifyPropertyChanged(nameof(AvailableChestCount));

                if (changed)
                {
                    var locDb = (this.OwnerState as Sessions.TrackerState)?.Locations;
                    locDb?.RefreshAccessibility();
                    Owner?.AutoUnpinIfAppropriate();
                }
            }
        }

        public bool HasUnclaimedItems
        {
            get
            {
                if (AvailableChestCount > 0)
                    return true;

                if (HostedItem != null && 0 == HostedItem.ProvidesCode(HostedItemCode))
                    return true;

                return false;
            }
        }

        // -------- Definition-data accessors ----------------------------------

        public AccessibilityRuleSet GateAccessibilityRules { get { return mGateAccessibilityRules; } }
        public AccessibilityRuleSet GateBypassRules { get { return mGateBypassRules; } }
        public AccessibilityRuleSet AccessibilityRules { get { return mAccessibilityRules; } }
        public AccessibilityRuleSet VisibilityRules { get { return mVisibilityRules; } }

        // -------- Computed / cached accessibility ---------------------------

        public AccessibilityLevel AccessibilityLevel { get { return mCachedAccessibility; } }
        public AccessibilityLevel GateAccessibilityLevel { get { return mCachedGateAccessibility; } }
        public bool Visible { get { return mbCachedVisibilty; } }

        public void ComputeGateDependencies(Dictionary<string, uint> aggregateGateRequirements, bool bIsRoot = true)
        {
            if (bIsRoot || AccessibilityLevel == AccessibilityLevel.Unlockable)
            {
                IConsumingItem consumer = GateItem as IConsumingItem;
                {
                    string code;
                    uint count;
                    if (consumer != null && consumer.GetPotentialConsumedItem(out code, out count))
                    {
                        if (aggregateGateRequirements.ContainsKey(code))
                            aggregateGateRequirements[code] = count + aggregateGateRequirements[code];
                        else
                            aggregateGateRequirements[code] = count;
                    }
                }
            }

            foreach (AccessibilityRule rule in GateAccessibilityRules.Rules)
            {
                foreach (AccessibilityRule.CodeRule code in rule.Codes)
                {
                    Section dependentSection = (this.OwnerState as Sessions.TrackerState)?.FindObjectForCode(code.mCode) as Section;
                    if (dependentSection != null)
                        dependentSection.ComputeGateDependencies(aggregateGateRequirements, false);
                }
            }

            foreach (AccessibilityRule rule in AccessibilityRules.Rules)
            {
                foreach (AccessibilityRule.CodeRule code in rule.Codes)
                {
                    Section dependentSection = (this.OwnerState as Sessions.TrackerState)?.FindObjectForCode(code.mCode) as Section;
                    if (dependentSection != null)
                        dependentSection.ComputeGateDependencies(aggregateGateRequirements, false);
                }
            }
        }

        public void RefreshAccessibility()
        {
            var owner = Owner;
            if (owner == null) return;

            var state = this.OwnerState as Sessions.TrackerState;

            if (GateItem != null)
            {
                mCachedGateAccessibility = Min(owner.BaseAccessibilityLevel, GateAccessibilityRules.GetAccessibilityWithoutModifiers(state));

                if (GateItem.ProvidesCode(GateItemCode) > 0)
                    mCachedGateAccessibility = AccessibilityLevel.Normal;
            }

            if (CapturedItem != null)
                mCachedAccessibility = Min(owner.BaseAccessibilityLevel, AccessibilityRules.GetAccessibilityWithoutModifiers(state));
            else
                mCachedAccessibility = Min(owner.BaseAccessibilityLevel, AccessibilityRules.GetAccessibility(state));

            if (mCachedAccessibility >= AccessibilityLevel.Inspect &&
                GateItem != null &&
                GateItem.ProvidesCode(GateItemCode) == 0)
            {
                Dictionary<string, uint> aggregateGateRequirements = new Dictionary<string, uint>();
                ComputeGateDependencies(aggregateGateRequirements);

                IConsumingItem consumer = GateItem as IConsumingItem;
                string code;
                uint localCount;
                if (consumer != null && consumer.GetPotentialConsumedItem(out code, out localCount))
                {
                    uint count = localCount;

                    if (aggregateGateRequirements.ContainsKey(code))
                        count = aggregateGateRequirements[code];

                    AccessibilityLevel _unused = AccessibilityLevel.Normal;
                    var itemDb = state?.Items;
                    uint providedCount = itemDb != null ? itemDb.ProviderCountForCode(code, out _unused) : 0u;

                    AccessibilityLevel bypassLevel = (!GateBypassRules.Empty && providedCount >= (count - localCount)) ? GateBypassRules.GetAccessibilityWithoutModifiers(state) : AccessibilityLevel.None;
                    AccessibilityLevel gateLevel = (providedCount >= count && GateAccessibilityLevel >= AccessibilityLevel.Unlockable) ? GateAccessibilityLevel : AccessibilityLevel.None;

                    if (bypassLevel <= AccessibilityLevel.SequenceBreak && gateLevel >= AccessibilityLevel.SequenceBreak)
                        mCachedAccessibility = AccessibilityLevel.Unlockable;
                    else
                        mCachedAccessibility = Max(Min(bypassLevel, mCachedAccessibility), gateLevel);
                }
            }

            mbCachedVisibilty = (VisibilityRules.GetAccessibilityForVisibility(state) >= AccessibilityLevel.Normal);

            NotifyPropertyChanged("AccessibilityLevel");
            NotifyPropertyChanged("GateAccessibilityLevel");
            NotifyPropertyChanged("Visible");
        }

        internal void SetOwner(Location newOwner)
        {
            mOwnerRef.Set(newOwner);
            VisualParent = newOwner;
        }
    }
}
