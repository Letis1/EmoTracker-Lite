using EmoTracker.Core;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Locations.Schema;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Media;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Globalization;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using EmoTracker.Data.Packages;

namespace EmoTracker.Data
{
    public class LocationDatabase : ObservableObject, ICodeProvider
    {
        internal Sessions.TrackerState State { get; set; }

        public class SuspendRefreshScope : IDisposable
        {
            readonly LocationDatabase mTarget;

            public SuspendRefreshScope(LocationDatabase target)
            {
                mTarget = target;
                mTarget?.PushSuspendRefresh();
            }

            public virtual void Dispose()
            {
                mTarget?.PopSuspendRefresh();
            }
        }

        Location mRoot;
        Location mLastClearedLocation;

        ObservableCollection<Location> mAllLocations = new ObservableCollection<Location>();
        Dictionary<Location, int> mLocationIndex = new Dictionary<Location, int>();
        ObservableCollection<Location> mPinnedLocations = new ObservableCollection<Location>();
        ObservableCollection<Location> mVisibleLocations = new ObservableCollection<Location>();

        private int mSuspendRefreshDepth;

        public bool SuspendRefresh
        {
            get { return mSuspendRefreshDepth > 0; }
        }

        internal void PushSuspendRefresh()
        {
            mSuspendRefreshDepth++;
        }

        internal void PopSuspendRefresh()
        {
            if (mSuspendRefreshDepth == 0)
            {
                this.State?.Scripts.OutputError("PopSuspendRefresh called with no matching Push — possible over-close bug");
                System.Diagnostics.Debug.Fail("PopSuspendRefresh: underflow — more Pops than Pushes");
                return;
            }

            mSuspendRefreshDepth--;

            if (mSuspendRefreshDepth == 0)
            {
                RefreshAccessibility(bPendingOnly: true);
            }
        }

        public Location Root
        {
            get { return mRoot; }
        }

        public Location LastClearedLocation
        {
            get { return mLastClearedLocation; }
            set { SetProperty(ref mLastClearedLocation, value); }
        }

        public IEnumerable<Location> AllLocations
        {
            get { return mAllLocations; }
        }

        public IEnumerable<Location> VisibleLocations
        {
            get { return mVisibleLocations; }
        }

        public IEnumerable<Location> PinnedLocations
        {
            get { return mPinnedLocations; }
        }

        readonly Locations.AccessibilityRuleCache mRuleCache = new Locations.AccessibilityRuleCache();
        internal Locations.AccessibilityRuleCache RuleCache => mRuleCache;

        public LocationDatabase()
        {
            mAllLocations.CollectionChanged += (_, __) => InvalidateNameIndex();
        }

        public void Reset()
        {
            LastClearedLocation = null;
            mAllLocations.Clear();
            mLocationIndex.Clear();
            mPinnedLocations.Clear();
            mVisibleLocations.Clear();
            mRoot = new Location();
            mRoot.OwnerState = this.State;
            mRoot.Color = "#212121";
            mRoot.OpenChestImage = ImageReference.FromExternalURI(new Uri("pack://application:,,,/EmoTrackerLite;component/Resources/chest_open.png"));
            mRoot.ClosedChestImage = ImageReference.FromExternalURI(new Uri("pack://application:,,,/EmoTrackerLite;component/Resources/chest_closed.png"));
        }

        public void ApplyPackageVisualProperties(Packages.Schema.PackageSettingsDto settings, LocationVisualProperties visual)
        {
            ImageReference openImg = ImageReference.FromPackRelativePath(this.State?.PackageInstance, settings.ChestOpenedImg);
            if (openImg != null)
                visual.OpenChestImage = openImg;

            ImageReference closedImg = ImageReference.FromPackRelativePath(this.State?.PackageInstance, settings.ChestUnopenedImg);
            if (closedImg != null)
                visual.ClosedChestImage = closedImg;

            if (settings.AlwaysAllowChestManipulation.HasValue)
                visual.AlwaysAllowChestManipulation = settings.AlwaysAllowChestManipulation.Value;
        }

        public bool LegacyLoad(GamePack package, Sessions.TrackerState state)
        {
            if (mAllLocations.Count > 0)
                return true;

            return IncrementalLoad("locations.json", package, true, state);
        }

        internal bool IncrementalLoad(string path, GamePack package, bool bLegacy = false, Sessions.TrackerState state = null)
        {
            if (bLegacy)
                this.State?.Scripts.OutputWarning("Loading legacy locations");
            else
                this.State?.Scripts.Output("Loading Locations: {0}", path);

            using (new LoggingBlock(state?.Scripts))
            using (new ScriptManager.CoalesceLocationCallbackScope(state?.Scripts ?? this.State?.Scripts))
            {
                try
                {
                    PushSuspendRefresh();

                    using (Stream s = package.Open(path, state?.PackageInstance?.ActiveVariant))
                    {
                        if (s != null)
                        {
                            using (StreamReader reader = new StreamReader(s))
                            {
                                foreach (LocationDto dto in LocationSchema.ParseLocationList(reader.ReadToEnd()))
                                {
                                    Location child = LoadLocation(mRoot, dto, state);
                                    if (child != null)
                                        mRoot.AddChild(child);
                                }
                            }
                        }
                        else
                        {
                            this.State?.Scripts.Output("File not found");
                        }
                    }
                }
                catch (Exception e)
                {
                    this.State?.Scripts.OutputException(e);
                }
                finally
                {
                    PopSuspendRefresh();
                }

                RefreshAccessibility();
            }

            return true;
        }

        internal AccessibilityLevel GetAccessibilityForCode(string code)
        {
            object codeObj = FindObjectForCode(code);

            Location l = codeObj as Location;
            if (l != null)
                return l.BaseAccessibilityLevel;

            Section s = codeObj as Section;
            if (s != null)
                return s.AccessibilityLevel;

            return AccessibilityLevel.Normal;
        }

        public uint ProviderCountForCode(string code, out AccessibilityLevel maxAccessibilityLevel)
        {
            code = code.ToLower();

            maxAccessibilityLevel = GetAccessibilityForCode(code);

            string[] components = code.Split('/');
            if (components.Length > 0)
            {
                Location location = FindLocation(components[0]);
                if (location != null)
                {
                    if (components.Length >= 2)
                    {
                        Section s = location.FindSection(components[1]);
                        if (s != null)
                        {
                            if (s.AccessibilityLevel >= AccessibilityLevel.Unlockable)
                                return 1;
                        }
                    }
                    else
                    {
                        if (location.BaseAccessibilityLevel >= AccessibilityLevel.Unlockable)
                            return 1;
                    }
                }
            }

            return 0;
        }

        public object FindObjectForCode(string code)
        {
            code = code.ToLower();

            string[] components = code.Split('/');
            if (components.Length > 0)
            {
                Location location = FindLocation(components[0]);
                if (location != null)
                {
                    if (components.Length >= 2)
                        return location.FindSection(components[1]);
                    else
                        return location;
                }
            }

            return null;
        }

        Dictionary<string, Location> mNameIndex;

        void EnsureNameIndex()
        {
            if (mNameIndex != null) return;
            var idx = new Dictionary<string, Location>(StringComparer.OrdinalIgnoreCase);
            foreach (Location location in mAllLocations)
            {
                if (location == null) continue;
                var nm = location.Name;
                if (string.IsNullOrEmpty(nm)) continue;
                if (!idx.ContainsKey(nm))
                    idx[nm] = location;
            }
            mNameIndex = idx;
        }

        internal void InvalidateNameIndex()
        {
            mNameIndex = null;
        }

        public Location FindLocation(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            EnsureNameIndex();
            return mNameIndex.TryGetValue(name, out var loc) ? loc : null;
        }

        public void PinLocation(Location location)
        {
            if (!mPinnedLocations.Contains(location))
            {
                mPinnedLocations.Insert(0, location);
            }
            else
            {
                mPinnedLocations.Move(mPinnedLocations.IndexOf(location), 0);
            }
        }

        public void UnpinLocation(Location location)
        {
            mPinnedLocations.Remove(location);
        }

        bool mbInRefresh = false;
        uint mPendingRefreshCount = 0;

        ScriptManager GetActiveScriptManager()
        {
            if (mRoot != null) return mRoot.GetScriptManager();
            return State?.Scripts;
        }

        MapDatabase ActiveMaps()
        {
            return State?.Maps;
        }

        public void RefreshAccessibility(bool bPendingOnly = false)
        {
            if (!SuspendRefresh)
            {
                if (!bPendingOnly)
                    ++mPendingRefreshCount;

                if (!mbInRefresh)
                {
                    bool bRefreshedAccessibility = false;

                    try
                    {
                        mbInRefresh = true;

                        using (ObservableObject.SuspendNotifications())
                        {
                            while (mPendingRefreshCount > 0)
                            {
                                mPendingRefreshCount = 0;
                                bRefreshedAccessibility = true;

                                mRuleCache.Clear();
                                this.State?.Scripts.ClearExpressionCache();

                                GetActiveScriptManager()?.InvokeStandardCallback(StandardCallback.AccessibilityUpdating);

                                if (mRoot != null)
                                    mRoot.RefreshAccessibility();

                                ActiveMaps()?.MarkVisibilityDirty();
                            }
                        }
                    }
                    finally
                    {
                        mbInRefresh = false;

                        ActiveMaps()?.UpdateVisibilityIfNecessary();

                        if (bRefreshedAccessibility)
                        {
                            GetActiveScriptManager()?.InvokeStandardCallback(StandardCallback.AccessibilityUpdated);
                        }
                    }
                }
            }
            else
            {
                mRuleCache.Clear();
                ++mPendingRefreshCount;
            }
        }

        void LoadLocationList(Location parent, IEnumerable<LocationDto> dtos, Sessions.TrackerState state)
        {
            foreach (LocationDto dto in dtos)
            {
                // A location can name its own parent, so the location we attach to is not
                // necessarily the one passed in.
                Location child = LoadLocation(parent, dto, state);
                if (child != null && child.Parent != null)
                    child.Parent.AddChild(child);
            }
        }

        Location LoadLocation(Location parent, LocationDto dto, Sessions.TrackerState state)
        {
            Location instance = new Location();
            instance.OwnerState = state;
            instance.Name = dto.Name;
            instance.ShortName = dto.ShortName;
            instance.Parent = parent;

            if (!string.IsNullOrWhiteSpace(dto.Parent))
            {
                Location newParent = FindObjectForCode(dto.Parent) as Location;
                if (newParent != null)
                    instance.Parent = newParent;
            }

            ApplyVisualProperties(dto.ChestOpenedImg, dto.ChestUnopenedImg, dto.AlwaysAllowChestManipulation, dto.AutoUnpinOnClear, instance);

            if (!string.IsNullOrWhiteSpace(dto.Color))
                instance.Color = dto.Color;

            foreach (string rule in dto.AccessRules ?? [])
                instance.AccessibilityRules.AddRule(rule);

            foreach (SectionDto sectionDto in dto.Sections ?? [])
            {
                Section section = new Section(instance);
                section.OwnerState = state;
                ApplyVisualProperties(sectionDto.ChestOpenedImg, sectionDto.ChestUnopenedImg, sectionDto.AlwaysAllowChestManipulation, sectionDto.AutoUnpinOnClear, section);

                section.Name = sectionDto.Name;
                section.ItemCaptureLayout = sectionDto.CaptureItemLayout;
                section.ShortName = sectionDto.ShortName;
                section.ChestCount = section.AvailableChestCount = sectionDto.ItemCount is > 0 ? (uint)sectionDto.ItemCount.Value : 0;
                section.ClearAsGroup = sectionDto.ClearAsGroup ?? true;
                section.CaptureItem = sectionDto.CaptureItem ?? false;

                if (ParseOffset(sectionDto.CaptureBadgeOffset, 2) is (double x, double y))
                {
                    section.CaptureBadge = true;
                    section.CaptureBadgeOffsetX = x;
                    section.CaptureBadgeOffsetY = y;
                }

                section.ClearOnCapture = sectionDto.ClearOnCapture ?? false;
                section.CapturePersist = sectionDto.CapturePersist ?? false;
                section.ShowGateItem = sectionDto.ShowGateItem ?? true;

                foreach (string rule in sectionDto.AccessRules ?? [])
                    section.AccessibilityRules.AddRule(rule);

                foreach (string rule in sectionDto.VisibilityRules ?? [])
                    section.VisibilityRules.AddRule(rule);

                foreach (string rule in sectionDto.GateAccessRules ?? [])
                    section.GateAccessibilityRules.AddRule(rule);

                foreach (string rule in sectionDto.GateBypassRules ?? [])
                    section.GateBypassRules.AddRule(rule);

                if (!string.IsNullOrWhiteSpace(sectionDto.Thumbnail))
                    section.Thumbnail = ImageReference.FromPackRelativePath(this.State?.PackageInstance, sectionDto.Thumbnail);

                section.HostedItemCode = sectionDto.HostedItem;
                section.GateItemCode = sectionDto.GateItem;

                if (section.ChestCount > 0 || !string.IsNullOrWhiteSpace(section.HostedItemCode))
                    instance.AddSection(section);
            }

            if (instance.HasLocalItems)
            {
                mVisibleLocations.Add(instance);

                foreach (MapLocationDto mapDto in dto.MapLocations ?? [])
                {
                    Map map = ActiveMaps()?.FindMap(mapDto.Map);
                    if (map == null)
                        continue;

                    double size = mapDto.Size ?? -1.0;
                    double borderThickness = mapDto.BorderThickness ?? -1.0;
                    double badgeSize = mapDto.BadgeSize ?? -1.0;

                    MapLocation mapLocation = new MapLocation();
                    mapLocation.OwnerState = state;
                    mapLocation.X = mapDto.X ?? 0.0;
                    mapLocation.Y = mapDto.Y ?? 0.0;
                    mapLocation.Size = size < 0 ? map.LocationSize : size;
                    mapLocation.BorderThickness = borderThickness < 0 ? map.LocationBorderThickness : borderThickness;
                    mapLocation.Location = instance;
                    mapLocation.AlwaysVisible = mapDto.AlwaysVisible ?? false;
                    mapLocation.EnableBadgeHitTest = mapDto.EnableBadgeHitTest ?? false;

                    if (badgeSize >= 0)
                    {
                        mapLocation.OverrideBadgeSize = true;
                        mapLocation.BadgeSize = badgeSize;
                    }

                    if (ParseAlignment(mapDto.BadgeAlignment) is Layout.ContentAlignment alignment)
                        mapLocation.BadgeAlignment = alignment;

                    if (ParseOffset(mapDto.BadgeOffset, 2, atLeast: true) is (double offsetX, double offsetY))
                    {
                        mapLocation.BadgeOffsetX = offsetX;
                        mapLocation.BadgeOffsetY = offsetY;
                    }

                    string[] restrictRules = mapDto.RestrictVisibilityRules is { Length: > 0 } restrict
                        ? restrict
                        : mapDto.VisibilityRules ?? [];
                    foreach (string rule in restrictRules)
                        mapLocation.RestrictVisibilityRules.AddRule(rule);

                    foreach (string rule in mapDto.ForceVisibilityRules ?? [])
                        mapLocation.ForceVisibilityRules.AddRule(rule);

                    foreach (string rule in mapDto.ForceInvisibilityRules ?? [])
                        mapLocation.ForceInvisibilityRules.AddRule(rule);

                    map.AddLocation(mapLocation);
                }
            }

            mLocationIndex[instance] = mAllLocations.Count;
            mAllLocations.Add(instance);

            LoadLocationList(instance, dto.Children ?? [], state);

            return instance;
        }

        void ApplyVisualProperties(string openChestImage, string closedChestImage, bool? alwaysAllowChestManipulation, bool? autoUnpinOnClear, LocationVisualProperties target)
        {
            ImageReference openImage = ImageReference.FromPackRelativePath(this.State?.PackageInstance, openChestImage);
            if (openImage != null)
                target.OpenChestImage = openImage;

            ImageReference closedImage = ImageReference.FromPackRelativePath(this.State?.PackageInstance, closedChestImage);
            if (closedImage != null)
                target.ClosedChestImage = closedImage;

            if (alwaysAllowChestManipulation.HasValue)
                target.AlwaysAllowChestManipulation = alwaysAllowChestManipulation.Value;

            if (autoUnpinOnClear.HasValue && !ReferenceEquals(target, Root))
                target.AutoUnpinOnClear = autoUnpinOnClear.Value;
        }

        // An unparsable alignment leaves the map location on its own default, unlike the
        // layout enums, which fall to the zero member.
        static Layout.ContentAlignment? ParseAlignment(string raw)
            => !string.IsNullOrEmpty(raw) && Enum.TryParse(raw, true, out Layout.ContentAlignment parsed)
                ? parsed
                : null;

        static (double x, double y)? ParseOffset(string raw, int parts, bool atLeast = false)
        {
            if (string.IsNullOrEmpty(raw))
                return null;

            string[] tokens = raw.Split(',');
            if (atLeast ? tokens.Length < parts : tokens.Length != parts)
                return null;

            if (double.TryParse(tokens[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double x)
                && double.TryParse(tokens[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double y))
                return (x, y);

            return null;
        }

        #region -- Save/Load --

        internal void Save(JObject root)
        {
            JObject locationDatabaseData = new JObject();

            JArray locationDataArray = new JArray();
            {
                foreach (Location location in VisibleLocations)
                {
                    JObject locationData = new JObject();

                    locationData["location_reference"] = GetPersistableLocationReference(location);
                    locationData["modified_by_user"] = location.ModifiedByUser;

                    JArray sectionDataArray = new JArray();
                    {
                        foreach (Section section in location.Sections)
                        {
                            JObject sectionData = new JObject();

                            sectionData["section_reference"] = location.GetPersistableSectionReference(section);
                            sectionData["available_chest_count"] = section.AvailableChestCount;

                            if (section.CapturedItem != null)
                            {
                                var itemDb = this.State?.Items;
                                sectionData["captured_item"] = itemDb?.GetPersistableItemReference(section.CapturedItem, allowAnyType: true);
                            }

                            sectionDataArray.Add(sectionData);
                        }
                    }

                    if (sectionDataArray.Count > 0)
                        locationData["sections"] = sectionDataArray;

                    JArray notesDataArray = location.NoteTakingSite.AsJsonArray();
                    if (notesDataArray != null)
                        locationData["notes"] = notesDataArray;

                    if (location.HasBadges)
                    {
                        JObject badgesData = new JObject();
                        foreach (var kvp in location.Badges)
                        {
                            var entry = kvp.Value;
                            JObject badgeData = new JObject();

                            if (entry.Image is ConcreteImageReference concrete)
                            {
                                string path = concrete.URI?.ToString()?.Replace("gamepackage://", "") ?? "";
                                badgeData["image"] = path;
                                if (!string.IsNullOrEmpty(concrete.Filter))
                                    badgeData["filter"] = concrete.Filter;
                            }
                            else if (entry.Image is FilterImageReference filtered && filtered.Reference is ConcreteImageReference baseRef)
                            {
                                string path = baseRef.URI?.ToString()?.Replace("gamepackage://", "") ?? "";
                                badgeData["image"] = path;
                                badgeData["filter"] = filtered.Filter;
                            }

                            if (badgeData.ContainsKey("image"))
                            {
                                badgeData["ox"] = entry.OffsetX;
                                badgeData["oy"] = entry.OffsetY;
                                badgesData[kvp.Key] = badgeData;
                            }
                        }
                        if (badgesData.Count > 0)
                            locationData["badges"] = badgesData;
                    }

                    locationDataArray.Add(locationData);
                }
            }

            if (locationDataArray.Count > 0)
                locationDatabaseData["locations"] = locationDataArray;

            JArray pinArray = new JArray();
            {
                foreach (Location pin in mPinnedLocations.Reverse())
                {
                    pinArray.Add(GetPersistableLocationReference(pin));
                }

                if (pinArray.Count > 0)
                    locationDatabaseData["pinned_locations"] = pinArray;
            }

            if (locationDatabaseData.Properties().Any())
                root["location_database"] = locationDatabaseData;
        }

        internal bool Load(JObject root)
        {
            PushSuspendRefresh();
            try
            {
                JObject locationDatabaseData = root.GetValue<JObject>("location_database");
                if (locationDatabaseData == null)
                    return true;

                JArray locationDataArray = locationDatabaseData.GetValue<JArray>("locations");
                if (locationDataArray == null)
                    return false;

                foreach (JObject locationData in locationDataArray)
                {
                    Location location = ResolvePersistableLocationReference(locationData.GetValue<string>("location_reference"));
                    if (location == null)
                        return false;

                    location.ModifiedByUser = locationData.GetValue<bool>("modified_by_user", false);

                    JArray sectionDataArray = locationData.GetValue<JArray>("sections");

                    if (sectionDataArray == null && location.Sections.Count() != 0)
                        return false;

                    if (sectionDataArray != null && location.Sections.Count() != sectionDataArray.Count)
                        return false;

                    foreach (JObject sectionData in sectionDataArray ?? new JArray())
                    {
                        Section section = location.ResolvePersistableSectionReference(sectionData.GetValue<string>("section_reference"));
                        if (section == null)
                            return false;

                        section.AvailableChestCount = sectionData.GetValue<uint>("available_chest_count");

                        string capturedItemRef = sectionData.GetValue<string>("captured_item");
                        {
                            var itemDb = this.State?.Items;
                            ITrackableItem captureItem = itemDb?.ResolvePersistableItemReference(capturedItemRef);

                            if (!string.IsNullOrWhiteSpace(capturedItemRef) && captureItem == null)
                                return false;

                            if (captureItem != null && !section.CaptureItem)
                                return false;

                            section.CapturedItem = captureItem;
                        }
                    }

                    location.NoteTakingSite.PopulateWithJsonArray(locationData.GetValue<JArray>("notes"));

                    JObject badgesData = locationData.GetValue<JObject>("badges");
                    if (badgesData != null)
                    {
                        foreach (JProperty badge in badgesData.Properties())
                        {
                            string key = badge.Name;
                            JObject badgeData = badge.Value as JObject;
                            if (badgeData == null) continue;
                            string imagePath = badgeData.GetValue<string>("image");
                            string filter = badgeData.GetValue<string>("filter");
                            double ox = badgeData.GetValue<double>("ox", 0);
                            double oy = badgeData.GetValue<double>("oy", 0);

                            if (!string.IsNullOrEmpty(imagePath))
                            {
                                ImageReference imageRef = ImageReference.FromPackRelativePath(this.State?.PackageInstance, imagePath, filter);
                                if (imageRef != null)
                                    location.AddBadge(key, imageRef, null, ox, oy);
                            }
                        }
                    }
                }

                JArray pinArray = locationDatabaseData.GetValue<JArray>("pinned_locations");
                if (pinArray != null)
                {
                    foreach (string locationRef in pinArray)
                    {
                        Location location = ResolvePersistableLocationReference(locationRef);
                        if (location == null)
                            return false;

                        location.Pinned = true;
                    }
                }

                return true;
            }
            finally
            {
                PopSuspendRefresh();
            }
        }

        public string GetPersistableLocationReference(Location location)
        {
            if (!mLocationIndex.TryGetValue(location, out int idx))
                throw new InvalidOperationException("Cannot generate persistable reference for location that is not in the LocationDatabase");

            if (!string.IsNullOrWhiteSpace(location.Name))
                return string.Format("{0}:{1}", idx, Uri.EscapeDataString(location.Name));
            else
                return string.Format("{0}", idx);
        }

        public Location ResolvePersistableLocationReference(string reference)
        {
            if (string.IsNullOrWhiteSpace(reference))
                return null;

            string[] tokens = reference.Split(new char[] { ':' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length < 1)
                return null;

            int idx = -1;
            if (!int.TryParse(tokens[0], out idx) || idx < 0 || idx > (mAllLocations.Count - 1))
                return null;

            Location location = mAllLocations[idx];

            if (tokens.Length >= 2)
            {
                if (!string.Equals(Uri.UnescapeDataString(tokens[1]), location.Name, StringComparison.OrdinalIgnoreCase))
                    return null;
            }

            return location;
        }

        #endregion
    }
}
