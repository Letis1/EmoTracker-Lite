using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Data.Media;
using EmoTracker.Data.Notes;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace EmoTracker.Data.Locations
{
    public class Location : LocationVisualProperties
    {
        public const string DefaultBadgeKey = "";

        private static AccessibilityLevel Min(AccessibilityLevel a, AccessibilityLevel b)
        {
            return (a < b) ? a : b;
        }

        private static AccessibilityLevel Max(AccessibilityLevel a, AccessibilityLevel b)
        {
            return (a > b) ? a : b;
        }

        ObservableCollection<Location> mChildren = new ObservableCollection<Location>();
        ObservableCollection<Section> mSections = new ObservableCollection<Section>();
        ObservableDictionary<string, BadgeEntry> mBadges = new ObservableDictionary<string, BadgeEntry>();
        ObservableCollection<BadgeEntry> mBadgeItems = new ObservableCollection<BadgeEntry>();

        AccessibilityRuleSet mAccessibility = new AccessibilityRuleSet();

        ModelReference<Location> mParentRef;
        ModelReference<Group> mGroupRef;

        AccessibilityLevel mCachedAccessibility = AccessibilityLevel.None;
        AccessibilityLevel mCachedBaseAccessibility = AccessibilityLevel.None;

        NoteTakingSite mNoteTakingSite;

        public Location()
        {
            mParentRef = new ModelReference<Location>(this);
            mGroupRef = new ModelReference<Group>(this);
            mBadges.CollectionChanged += Badges_CollectionChanged;
            mNoteTakingSite = new NoteTakingSite();
            mNoteTakingSite.Owner = this;
        }

        public Location(EmoTracker.Core.DataModel.ITrackerStateContext state)
        {
            mParentRef = new ModelReference<Location>(this);
            mGroupRef = new ModelReference<Group>(this);
            mBadges.CollectionChanged += Badges_CollectionChanged;
            OwnerState = state;
            mNoteTakingSite = new NoteTakingSite();
            mNoteTakingSite.Owner = this;
        }

        // -------- KVMutable properties ----------------------------------------

        private string _name;
        public string Name
        {
            get => _name;
            set
            {
                if (SetProperty(ref _name, value))
                    OnNameChanged();
            }
        }

        void OnNameChanged()
        {
            NotifyPropertyChanged("ShortName");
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

        private bool _modifiedByUser;
        public bool ModifiedByUser
        {
            get => _modifiedByUser;
            set => SetProperty(ref _modifiedByUser, value);
        }

        private string _colorRaw;
        private string ColorRaw
        {
            get => _colorRaw;
            set => SetProperty(ref _colorRaw, value);
        }

        public string Color
        {
            get
            {
                var raw = ColorRaw;
                if (raw != null) return raw;

                var parent = Parent;
                if (parent != null) return parent.Color;

                return null;
            }
            set { ColorRaw = value; NotifyPropertyChanged(); }
        }

        private ImageReference _thumbnail;
        public ImageReference Thumbnail
        {
            get => _thumbnail;
            set => SetProperty(ref _thumbnail, value);
        }

        private bool _hasAvailableItems;
        public bool HasAvailableItems
        {
            get => _hasAvailableItems;
            set => SetProperty(ref _hasAvailableItems, value);
        }

        private bool _hasVisibleSections;
        public bool HasVisibleSections
        {
            get => _hasVisibleSections;
            set => SetProperty(ref _hasVisibleSections, value);
        }

        // -------- Pinned (always fires side-effects) -------------------------

        private bool _pinned;
        public bool Pinned
        {
            get => _pinned;
            set
            {
                _pinned = value;
                NotifyPropertyChanged();
                var locDb = (this.OwnerState as Sessions.TrackerState)?.Locations;
                if (value)
                    locDb?.PinLocation(this);
                else
                    locDb?.UnpinLocation(this);
            }
        }

        // -------- Cross-references -------------------------------------------

        public Location Parent
        {
            get { return mParentRef.Target; }
            set
            {
                var current = mParentRef.Target;
                if (ReferenceEquals(current, value)) return;
                NotifyPropertyChanging();
                mParentRef.Set(value);
                VisualParent = value;
                NotifyPropertyChanged();
            }
        }

        public Group Group
        {
            get
            {
                var local = mGroupRef.Target;
                if (local != null) return local;

                var parent = Parent;
                if (parent != null) return parent.Group;

                return null;
            }
            set { mGroupRef.Set(value); NotifyPropertyChanged(); }
        }

        // -------- Owned children / sections collections ----------------------

        public IEnumerable<Location> Children
        {
            get { return mChildren; }
        }

        public IEnumerable<Section> Sections
        {
            get { return mSections; }
        }

        public bool HasLocalItems
        {
            get { return mSections.Count > 0; }
        }

        public Section FindSection(string name)
        {
            foreach (Section s in Sections)
            {
                if (name.Equals(s.Name, StringComparison.OrdinalIgnoreCase))
                    return s;
            }

            return null;
        }

        public bool AddChild(Location child)
        {
            if (child != null && !mChildren.Contains(child))
            {
                mChildren.Add(child);
                return true;
            }

            return false;
        }

        public bool AddSection(Section section)
        {
            if (section != null && !mSections.Contains(section))
            {
                mSections.Add(section);
                return true;
            }

            return false;
        }

        // -------- Definition data accessors ----------------------------------

        public AccessibilityRuleSet AccessibilityRules { get { return mAccessibility; } }

        public AccessibilityLevel BaseAccessibilityLevel { get { return mCachedBaseAccessibility; } }
        public AccessibilityLevel AccessibilityLevel { get { return mCachedAccessibility; } }

        public uint AvailableItemCount
        {
            get
            {
                uint count = 0;
                foreach (Section s in Sections)
                {
                    count += s.AvailableChestCount;

                    if (s.HostedItem != null && 0 == s.HostedItem.ProvidesCode(s.HostedItemCode))
                        ++count;
                }

                return count;
            }
        }

        // -------- Domain operations -------------------------------------------

        public void FullClearAllPossible()
        {
            int numClearedSections = 0;
            foreach (Section s in Sections)
            {
                bool alwaysAllow = (this.OwnerState as Sessions.TrackerState)?.Settings?.AlwaysAllowClearing
                                   ?? ApplicationSettings.Instance.AlwaysAllowClearing;
                if (AlwaysAllowChestManipulation || s.AccessibilityLevel >= AccessibilityLevel.Unlockable || alwaysAllow)
                {
                    if (s.Visible)
                    {
                        if (s.HostedItem != null)
                            s.HostedItem.AdvanceToCode(s.HostedItemCode);

                        s.AvailableChestCount = 0;

                        if (s.CapturedItem != null && s.CaptureBadge)
                            s.CapturedItem = null;

                        ++numClearedSections;
                    }
                }
            }

            if (numClearedSections >= Sections.Count() && AutoUnpinOnClear)
                Pinned = false;
        }

        public void AutoUnpinIfAppropriate()
        {
            if (!AutoUnpinOnClear)
                return;

            if (!Pinned)
                return;

            foreach (Section section in Sections)
            {
                if (section.Visible && section.HasUnclaimedItems)
                    return;
            }

            Pinned = false;
        }

        public void RefreshAccessibility()
        {
            AccessibilityLevel prevBaseAccessibility = mCachedBaseAccessibility;
            AccessibilityLevel prevAccessibility = mCachedAccessibility;

            var __ruleState = this.OwnerState as Sessions.TrackerState;
            mCachedBaseAccessibility = AccessibilityRules.GetAccessibility(__ruleState);
            if (Parent != null)
                mCachedBaseAccessibility = Min(mCachedBaseAccessibility, Parent.BaseAccessibilityLevel);

            AccessibilityLevel localAccessibility = AccessibilityLevel.None;
            AccessibilityLevel localMinCompletableAccessibility = AccessibilityLevel.Normal;
            HasAvailableItems = false;
            HasVisibleSections = false;

            if (mSections.Count > 0)
            {
                Dictionary<string, uint> aggregateGateRequirements = new Dictionary<string, uint>();
                HashSet<IConsumingItem> processedGateItems = new HashSet<IConsumingItem>();

                int numAccessibleSections = 0;
                int numAccessibleSectionsWithItems = 0;
                int numAccessibleSectionsWithInspectableItems = 0;
                int numSectionsWithItems = 0;
                uint numAccessibleItems = 0;
                uint numInspectableItems = 0;

                foreach (Section section in Sections)
                {
                    section.RefreshAccessibility();

                    if (section.Visible)
                        HasVisibleSections = true;
                    else
                        continue;

                    if (section.HasUnclaimedItems)
                    {
                        ++numSectionsWithItems;

                        if (section.AccessibilityLevel >= AccessibilityLevel.SequenceBreak)
                        {
                            localMinCompletableAccessibility = Min(localMinCompletableAccessibility, section.AccessibilityLevel);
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
                                ++numAccessibleItems;

                            if (section.AccessibilityLevel == AccessibilityLevel.Unlockable)
                            {
                                IConsumingItem consumer = section.GateItem as IConsumingItem;
                                if (consumer != null)
                                {
                                    if (!processedGateItems.Contains(consumer))
                                    {
                                        if (consumer.GetPotentialConsumedItem(out string code, out uint count))
                                        {
                                            if (count > 0 && !string.IsNullOrWhiteSpace(code))
                                            {
                                                if (aggregateGateRequirements.ContainsKey(code))
                                                    aggregateGateRequirements[code] = count + aggregateGateRequirements[code];
                                                else
                                                    aggregateGateRequirements[code] = count;
                                            }
                                        }

                                        processedGateItems.Add(consumer);
                                    }
                                }
                            }
                        }
                    }
                }

                mCachedAccessibility = mCachedBaseAccessibility;

                if (numAccessibleItems > 0)
                {
                    HasAvailableItems = true;
                    if (Group != null)
                        Group.HasAvailableItems = true;

                    if (numAccessibleSectionsWithItems < numSectionsWithItems || (numInspectableItems > 0 && numInspectableItems < numAccessibleItems))
                        mCachedAccessibility = AccessibilityLevel.Partial;
                    else if (localAccessibility >= AccessibilityLevel.SequenceBreak)
                        mCachedAccessibility = localMinCompletableAccessibility;
                    else
                        mCachedAccessibility = localAccessibility;

                    var itemDbForGates = (this.OwnerState as Sessions.TrackerState)?.Items;
                    if (itemDbForGates != null)
                    {
                        foreach (var entry in aggregateGateRequirements)
                        {
                            AccessibilityLevel _unused;
                            if (itemDbForGates.ProviderCountForCode(entry.Key, out _unused) < entry.Value)
                            {
                                mCachedAccessibility = AccessibilityLevel.Partial;
                                break;
                            }
                        }
                    }
                }
                else if (numSectionsWithItems > 0)
                {
                    mCachedAccessibility = AccessibilityLevel.None;
                }
                else if (numSectionsWithItems == 0)
                {
                    mCachedAccessibility = AccessibilityLevel.Cleared;

                    if (AutoUnpinOnClear)
                        Pinned = false;

                    if (mCachedBaseAccessibility != prevBaseAccessibility)
                    {
                        var locDbForClear = (this.OwnerState as Sessions.TrackerState)?.Locations;
                        if (locDbForClear != null)
                            locDbForClear.LastClearedLocation = this;
                    }
                }
            }
            else
            {
                mCachedAccessibility = mCachedBaseAccessibility;
            }

            NotifyPropertyChanged("BaseAccessibilityLevel");
            NotifyPropertyChanged("AccessibilityLevel");

            foreach (Location child in Children)
            {
                child.RefreshAccessibility();
            }
        }

        // -------- Section References (persistable) ---------------------------

        public string GetPersistableSectionReference(Section section)
        {
            int idx = mSections.IndexOf(section);

            if (idx < 0)
                throw new InvalidOperationException("Cannot generate persistable reference for section that is not in the parent location");

            if (!string.IsNullOrWhiteSpace(section.Name))
                return string.Format("{0}:{1}", idx, Uri.EscapeDataString(section.Name));
            else
                return string.Format("{0}", idx);
        }

        public Section ResolvePersistableSectionReference(string reference)
        {
            if (string.IsNullOrWhiteSpace(reference))
                return null;

            string[] tokens = reference.Split(new char[] { ':' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length < 1)
                return null;

            int idx = -1;
            if (!int.TryParse(tokens[0], out idx) || idx < 0 || idx > (mSections.Count - 1))
                return null;

            Section section = mSections[idx];

            if (tokens.Length >= 2)
            {
                string name = Uri.UnescapeDataString(tokens[1]);

                if (!string.Equals(name, section.Name, StringComparison.OrdinalIgnoreCase))
                    return null;
            }

            return section;
        }

        // -------- INoteTaking -------------------------------------------------

        public NoteTakingSite NoteTakingSite { get { return mNoteTakingSite; } }

        // -------- Badges ------------------------------------------------------

        public ObservableDictionary<string, BadgeEntry> Badges { get { return mBadges; } }
        public ObservableCollection<BadgeEntry> BadgeItems { get { return mBadgeItems; } }
        public bool HasBadges { get { return mBadges.Count > 0; } }

        public ImageReference AddBadge(string imageRef, string filterSpec = null)
        {
            try
            {
                var pi = (this.OwnerState as Sessions.TrackerState)?.PackageInstance
                    ?? Sessions.ActiveSession.Primary?.PackageInstance;
                ImageReference badge = ImageReference.FromPackRelativePath(pi, imageRef, filterSpec);
                if (badge == null) return null;
                mBadges[DefaultBadgeKey] = new BadgeEntry(DefaultBadgeKey, badge);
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
                ImageReference badge = ImageReference.FromImageReference(imageRef, filter);
                if (badge == null) return null;
                mBadges[DefaultBadgeKey] = new BadgeEntry(DefaultBadgeKey, badge);
                return badge;
            }
            catch
            {
                return null;
            }
        }

        public ImageReference AddBadge(string key, ImageReference imageRef, string filter = null, double offsetX = 0, double offsetY = 0)
        {
            try
            {
                ImageReference badge = ImageReference.FromImageReference(imageRef, filter);
                if (badge == null) return null;
                mBadges[key] = new BadgeEntry(key, badge, offsetX, offsetY);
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
                if (badge == null) return;
                string keyToRemove = null;
                foreach (var kvp in mBadges)
                {
                    if (kvp.Value.Image == badge || (kvp.Value.Image != null && kvp.Value.Image.Equals(badge)))
                    {
                        keyToRemove = kvp.Key;
                        break;
                    }
                }
                if (keyToRemove != null)
                    mBadges.Remove(keyToRemove);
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
                    mBadges.Remove(key);
            }
            catch
            {
            }
        }

        public void ClearBadges()
        {
            mBadges.Clear();
        }

        private void SyncBadgeItems()
        {
            mBadgeItems.Clear();
            foreach (var kvp in mBadges)
                mBadgeItems.Add(kvp.Value);
        }

        private void Badges_CollectionChanged(object sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            SyncBadgeItems();
            NotifyPropertyChanged("HasBadges");
        }
    }
}
