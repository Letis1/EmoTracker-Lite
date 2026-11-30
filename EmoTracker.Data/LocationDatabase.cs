using EmoTracker.Core;
using EmoTracker.Data.Abstracts;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Layout;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Locations.Schema;
using EmoTracker.Data.Media;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Packages.Schema;
using EmoTracker.Data.Sessions;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Data;

public class LocationDatabase : ObservableObject, ICodeProvider
{
    internal TrackerState State { get; set; }

    public class SuspendRefreshScope : IDisposable
    {
        readonly LocationDatabase _target;

        public SuspendRefreshScope(LocationDatabase target)
        {
            _target = target;
            _target?.PushSuspendRefresh();
        }

        public virtual void Dispose()
        {
            _target?.PopSuspendRefresh();
        }
    }

    readonly ObservableCollection<Location> _allLocations = [];
    readonly Dictionary<Location, int> _locationIndex = [];
    readonly ObservableCollection<Location> _pinnedLocations = [];
    readonly ObservableCollection<Location> _visibleLocations = [];

    int _suspendRefreshDepth;

    public bool SuspendRefresh => _suspendRefreshDepth > 0;

    internal void PushSuspendRefresh()
    {
        _suspendRefreshDepth++;
    }

    internal void PopSuspendRefresh()
    {
        if (_suspendRefreshDepth == 0)
        {
            State?.Scripts.OutputError("PopSuspendRefresh called with no matching Push — possible over-close bug");
            Debug.Fail("PopSuspendRefresh: underflow — more Pops than Pushes");
            return;
        }

        _suspendRefreshDepth--;

        if (_suspendRefreshDepth == 0)
        {
            RefreshAccessibility(pendingOnly: true);
        }
    }

    public Location Root { get; private set; }

    public Location LastClearedLocation
    {
        get;
        set => SetProperty(ref field, value);
    }

    public IEnumerable<Location> AllLocations => _allLocations;

    public IEnumerable<Location> VisibleLocations => _visibleLocations;

    public IEnumerable<Location> PinnedLocations => _pinnedLocations;

    internal AccessibilityRuleCache RuleCache { get; } = new AccessibilityRuleCache();

    public LocationDatabase()
    {
        _allLocations.CollectionChanged += (_, __) => InvalidateNameIndex();
    }

    public void Reset()
    {
        LastClearedLocation = null;
        _allLocations.Clear();
        _locationIndex.Clear();
        _pinnedLocations.Clear();
        _visibleLocations.Clear();
        Root = new Location();
        Root.OwnerState = State;
        Root.Color = "#212121";
        Root.OpenChestImage =
            ImageReference.FromExternalURI(
                new Uri("pack://application:,,,/EmoTrackerLite;component/Resources/chest_open.png"));
        Root.ClosedChestImage =
            ImageReference.FromExternalURI(
                new Uri("pack://application:,,,/EmoTrackerLite;component/Resources/chest_closed.png"));
    }

    public void ApplyPackageVisualProperties(PackageSettingsDto settings, LocationVisualProperties visual)
    {
        var openImg = ImageReference.FromPackRelativePath(State?.PackageInstance, settings.ChestOpenedImg);
        if (openImg != null)
        {
            visual.OpenChestImage = openImg;
        }

        var closedImg =
            ImageReference.FromPackRelativePath(State?.PackageInstance, settings.ChestUnopenedImg);
        if (closedImg != null)
        {
            visual.ClosedChestImage = closedImg;
        }

        if (settings.AlwaysAllowChestManipulation.HasValue)
        {
            visual.AlwaysAllowChestManipulation = settings.AlwaysAllowChestManipulation.Value;
        }
    }

    public bool LegacyLoad(GamePack package, TrackerState state)
    {
        return _allLocations.Count > 0 || IncrementalLoad("locations.json", package, true, state);
    }

    internal bool IncrementalLoad(string path, GamePack package, bool legacy = false, TrackerState state = null)
    {
        if (legacy)
        {
            State?.Scripts.OutputWarning("Loading legacy locations");
        }
        else
        {
            State?.Scripts.Output("Loading Locations: {0}", path);
        }

        using (new LoggingBlock(state?.Scripts))
        using (new ScriptManager.CoalesceLocationCallbackScope(state?.Scripts ?? State?.Scripts))
        {
            try
            {
                PushSuspendRefresh();

                using (var s = package.Open(path, state?.PackageInstance?.ActiveVariant))
                {
                    if (s != null)
                    {
                        using (var reader = new StreamReader(s))
                        {
                            foreach (var dto in LocationSchema.ParseLocationList(reader.ReadToEnd()))
                            {
                                var child = LoadLocation(Root, dto, state);
                                if (child != null)
                                {
                                    Root.AddChild(child);
                                }
                            }
                        }
                    }
                    else
                    {
                        State?.Scripts.Output("File not found");
                    }
                }
            }
            catch (Exception e)
            {
                State?.Scripts.OutputException(e);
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
        var codeObj = FindObjectForCode(code);

        var l = codeObj as Location;
        if (l != null) { return l.BaseAccessibilityLevel; }

        var s = codeObj as Section;
        return s != null ? s.AccessibilityLevel : AccessibilityLevel.Normal;
    }

    public uint ProviderCountForCode(string code, out AccessibilityLevel maxAccessibilityLevel)
    {
        code = code.ToLower();

        maxAccessibilityLevel = GetAccessibilityForCode(code);

        var components = code.Split('/');
        if (components.Length > 0)
        {
            var location = FindLocation(components[0]);
            if (location != null)
            {
                if (components.Length >= 2)
                {
                    var s = location.FindSection(components[1]);
                    if (s != null)
                    {
                        if (s.AccessibilityLevel >= AccessibilityLevel.Unlockable) { return 1; }
                    }
                }
                else
                {
                    if (location.BaseAccessibilityLevel >= AccessibilityLevel.Unlockable) { return 1; }
                }
            }
        }

        return 0;
    }

    public object FindObjectForCode(string code)
    {
        code = code.ToLower();

        var components = code.Split('/');
        if (components.Length > 0)
        {
            var location = FindLocation(components[0]);
            if (location != null)
            {
                return components.Length >= 2 ? location.FindSection(components[1]) : location;
            }
        }

        return null;
    }

    Dictionary<string, Location> _nameIndex;

    void EnsureNameIndex()
    {
        if (_nameIndex != null) { return; }

        var idx = new Dictionary<string, Location>(StringComparer.OrdinalIgnoreCase);
        foreach (var location in _allLocations)
        {
            if (location == null) { continue; }

            var nm = location.Name;
            if (string.IsNullOrEmpty(nm)) { continue; }

            if (!idx.ContainsKey(nm))
            {
                idx[nm] = location;
            }
        }

        _nameIndex = idx;
    }

    internal void InvalidateNameIndex()
    {
        _nameIndex = null;
    }

    public Location FindLocation(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) { return null; }

        EnsureNameIndex();
        return _nameIndex.TryGetValue(name, out var loc) ? loc : null;
    }

    public void PinLocation(Location location)
    {
        if (!_pinnedLocations.Contains(location))
        {
            _pinnedLocations.Insert(0, location);
        }
        else
        {
            _pinnedLocations.Move(_pinnedLocations.IndexOf(location), 0);
        }
    }

    public void UnpinLocation(Location location)
    {
        _pinnedLocations.Remove(location);
    }

    bool _inRefresh = false;
    uint _pendingRefreshCount = 0;

    ScriptManager GetActiveScriptManager()
    {
        return Root != null ? Root.GetScriptManager() : (State?.Scripts);
    }

    MapDatabase ActiveMaps()
    {
        return State?.Maps;
    }

    public void RefreshAccessibility(bool pendingOnly = false)
    {
        if (!SuspendRefresh)
        {
            if (!pendingOnly)
            {
                ++_pendingRefreshCount;
            }

            if (!_inRefresh)
            {
                var refreshedAccessibility = false;

                try
                {
                    _inRefresh = true;

                    using (SuspendNotifications())
                    {
                        while (_pendingRefreshCount > 0)
                        {
                            _pendingRefreshCount = 0;
                            refreshedAccessibility = true;

                            RuleCache.Clear();
                            State?.Scripts.ClearExpressionCache();

                            GetActiveScriptManager()?.InvokeStandardCallback(StandardCallback.AccessibilityUpdating);

                            Root?.RefreshAccessibility();

                            ActiveMaps()?.MarkVisibilityDirty();
                        }
                    }
                }
                finally
                {
                    _inRefresh = false;

                    ActiveMaps()?.UpdateVisibilityIfNecessary();

                    if (refreshedAccessibility)
                    {
                        GetActiveScriptManager()?.InvokeStandardCallback(StandardCallback.AccessibilityUpdated);
                    }
                }
            }
        }
        else
        {
            RuleCache.Clear();
            ++_pendingRefreshCount;
        }
    }

    void LoadLocationList(Location parent, IEnumerable<LocationDto> dtos, TrackerState state)
    {
        foreach (var dto in dtos)
        {
            // A location can name its own parent, so the location we attach to is not
            // necessarily the one passed in.
            var child = LoadLocation(parent, dto, state);
            if (child != null && child.Parent != null)
            {
                child.Parent.AddChild(child);
            }
        }
    }

    Location LoadLocation(Location parent, LocationDto dto, TrackerState state)
    {
        var instance = new Location();
        instance.OwnerState = state;
        instance.Name = dto.Name;
        instance.ShortName = dto.ShortName;
        instance.ItemCaptureLayout = dto.CaptureItemLayout;
        instance.Parent = parent;

        if (!string.IsNullOrWhiteSpace(dto.Parent))
        {
            var newParent = FindObjectForCode(dto.Parent) as Location;
            if (newParent != null)
            {
                instance.Parent = newParent;
            }
        }

        ApplyVisualProperties(dto.ChestOpenedImg, dto.ChestUnopenedImg, dto.AlwaysAllowChestManipulation,
            dto.AutoUnpinOnClear, instance);

        if (!string.IsNullOrWhiteSpace(dto.Color))
        {
            instance.Color = dto.Color;
        }

        foreach (var rule in dto.AccessRules ?? [])
        {
            instance.AccessibilityRules.AddRule(rule);
        }

        foreach (var sectionDto in dto.Sections ?? [])
        {
            var section = new Section(instance);
            section.OwnerState = state;
            ApplyVisualProperties(sectionDto.ChestOpenedImg, sectionDto.ChestUnopenedImg,
                sectionDto.AlwaysAllowChestManipulation, sectionDto.AutoUnpinOnClear, section);

            section.Name = sectionDto.Name;
            section.ItemCaptureLayout = sectionDto.CaptureItemLayout;
            section.ShortName = sectionDto.ShortName;
            section.ChestCount = section.AvailableChestCount =
                sectionDto.ItemCount is > 0 ? (uint)sectionDto.ItemCount.Value : 0;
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

            foreach (var rule in sectionDto.AccessRules ?? [])
            {
                section.AccessibilityRules.AddRule(rule);
            }

            foreach (var rule in sectionDto.VisibilityRules ?? [])
            {
                section.VisibilityRules.AddRule(rule);
            }

            foreach (var rule in sectionDto.GateAccessRules ?? [])
            {
                section.GateAccessibilityRules.AddRule(rule);
            }

            foreach (var rule in sectionDto.GateBypassRules ?? [])
            {
                section.GateBypassRules.AddRule(rule);
            }

            if (!string.IsNullOrWhiteSpace(sectionDto.Thumbnail))
            {
                section.Thumbnail = ImageReference.FromPackRelativePath(State?.PackageInstance, sectionDto.Thumbnail);
            }

            section.HostedItemCode = sectionDto.HostedItem;
            section.GateItemCode = sectionDto.GateItem;

            if (section.ChestCount > 0 || !string.IsNullOrWhiteSpace(section.HostedItemCode))
            {
                instance.AddSection(section);
            }
        }

        if (instance.HasLocalItems)
        {
            _visibleLocations.Add(instance);

            foreach (var mapDto in dto.MapLocations ?? [])
            {
                var map = ActiveMaps()?.FindMap(mapDto.Map);
                if (map == null) { continue; }

                var size = mapDto.Size ?? -1.0;
                var borderThickness = mapDto.BorderThickness ?? -1.0;
                var badgeSize = mapDto.BadgeSize ?? -1.0;

                var mapLocation = new MapLocation();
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

                if (ParseAlignment(mapDto.BadgeAlignment) is ContentAlignment alignment)
                {
                    mapLocation.BadgeAlignment = alignment;
                }

                if (ParseOffset(mapDto.BadgeOffset, 2, atLeast: true) is (double offsetX, double offsetY))
                {
                    mapLocation.BadgeOffsetX = offsetX;
                    mapLocation.BadgeOffsetY = offsetY;
                }

                var restrictRules = mapDto.RestrictVisibilityRules is { Length: > 0 } restrict
                    ? restrict
                    : mapDto.VisibilityRules ?? [];
                foreach (var rule in restrictRules)
                {
                    mapLocation.RestrictVisibilityRules.AddRule(rule);
                }

                foreach (var rule in mapDto.ForceVisibilityRules ?? [])
                {
                    mapLocation.ForceVisibilityRules.AddRule(rule);
                }

                foreach (var rule in mapDto.ForceInvisibilityRules ?? [])
                {
                    mapLocation.ForceInvisibilityRules.AddRule(rule);
                }

                map.AddLocation(mapLocation);
            }
        }

        _locationIndex[instance] = _allLocations.Count;
        _allLocations.Add(instance);

        LoadLocationList(instance, dto.Children ?? [], state);

        return instance;
    }

    void ApplyVisualProperties(string openChestImage, string closedChestImage, bool? alwaysAllowChestManipulation,
        bool? autoUnpinOnClear, LocationVisualProperties target)
    {
        var openImage = ImageReference.FromPackRelativePath(State?.PackageInstance, openChestImage);
        if (openImage != null)
        {
            target.OpenChestImage = openImage;
        }

        var closedImage = ImageReference.FromPackRelativePath(State?.PackageInstance, closedChestImage);
        if (closedImage != null)
        {
            target.ClosedChestImage = closedImage;
        }

        if (alwaysAllowChestManipulation.HasValue)
        {
            target.AlwaysAllowChestManipulation = alwaysAllowChestManipulation.Value;
        }

        if (autoUnpinOnClear.HasValue && !ReferenceEquals(target, Root))
        {
            target.AutoUnpinOnClear = autoUnpinOnClear.Value;
        }
    }

    // An unparsable alignment leaves the map location on its own default, unlike the
    // layout enums, which fall to the zero member.
    static ContentAlignment? ParseAlignment(string raw)
    {
        return !string.IsNullOrEmpty(raw) && Enum.TryParse(raw, true, out ContentAlignment parsed)
            ? parsed
            : null;
    }

    static (double x, double y)? ParseOffset(string raw, int parts, bool atLeast = false)
    {
        if (string.IsNullOrEmpty(raw)) { return null; }

        var tokens = raw.Split(',');
        if (atLeast ? tokens.Length < parts : tokens.Length != parts) { return null; }

        return double.TryParse(tokens[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
               && double.TryParse(tokens[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var y)
            ? (x, y)
            : null;
    }

    #region -- Save/Load --

    internal void Save(JObject root)
    {
        JObject locationDatabaseData = [];

        JArray locationDataArray = [];
        {
            foreach (var location in VisibleLocations)
            {
                var locationData = new JObject
                {
                    ["location_reference"] = GetPersistableLocationReference(location),
                    ["modified_by_user"] = location.ModifiedByUser,
                };

                JArray sectionDataArray = [];
                {
                    foreach (var section in location.Sections)
                    {
                        var sectionData = new JObject
                        {
                            ["section_reference"] = location.GetPersistableSectionReference(section),
                            ["available_chest_count"] = section.AvailableChestCount,
                        };

                        if (section.CapturedItem != null)
                        {
                            var itemDb = State?.Items;
                            sectionData["captured_item"] =
                                itemDb?.GetPersistableItemReference(section.CapturedItem, allowAnyType: true);
                        }

                        sectionDataArray.Add(sectionData);
                    }
                }

                if (sectionDataArray.Count > 0)
                {
                    locationData["sections"] = sectionDataArray;
                }

                var notesDataArray = location.NoteTakingSite.AsJsonArray();
                if (notesDataArray != null)
                {
                    locationData["notes"] = notesDataArray;
                }

                if (location.HasBadges)
                {
                    JObject badgesData = [];
                    foreach (var kvp in location.Badges)
                    {
                        var entry = kvp.Value;
                        JObject badgeData = [];

                        if (entry.Image is ConcreteImageReference concrete)
                        {
                            var path = concrete.URI?.ToString()?.Replace("gamepackage://", "") ?? "";
                            badgeData["image"] = path;
                            if (!string.IsNullOrEmpty(concrete.Filter))
                            {
                                badgeData["filter"] = concrete.Filter;
                            }
                        }
                        else if (entry.Image is FilterImageReference filtered &&
                                 filtered.Reference is ConcreteImageReference baseRef)
                        {
                            var path = baseRef.URI?.ToString()?.Replace("gamepackage://", "") ?? "";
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
                    {
                        locationData["badges"] = badgesData;
                    }
                }

                locationDataArray.Add(locationData);
            }
        }

        if (locationDataArray.Count > 0)
        {
            locationDatabaseData["locations"] = locationDataArray;
        }

        JArray pinArray = [];
        {
            foreach (var pin in _pinnedLocations.Reverse())
            {
                pinArray.Add(GetPersistableLocationReference(pin));
            }

            if (pinArray.Count > 0)
            {
                locationDatabaseData["pinned_locations"] = pinArray;
            }
        }

        if (locationDatabaseData.Properties().Any())
        {
            root["location_database"] = locationDatabaseData;
        }
    }

    internal bool Load(JObject root)
    {
        PushSuspendRefresh();
        try
        {
            var locationDatabaseData = root.GetValue<JObject>("location_database");
            if (locationDatabaseData == null) { return true; }

            var locationDataArray = locationDatabaseData.GetValue<JArray>("locations");
            if (locationDataArray == null) { return false; }

            foreach (JObject locationData in locationDataArray)
            {
                var location =
                    ResolvePersistableLocationReference(locationData.GetValue<string>("location_reference"));
                if (location == null) { return false; }

                location.ModifiedByUser = locationData.GetValue<bool>("modified_by_user", false);

                var sectionDataArray = locationData.GetValue<JArray>("sections");

                if (sectionDataArray == null && location.Sections.Count() != 0) { return false; }

                if (sectionDataArray != null && location.Sections.Count() != sectionDataArray.Count) { return false; }

                foreach (JObject sectionData in sectionDataArray ?? [])
                {
                    var section =
                        location.ResolvePersistableSectionReference(sectionData.GetValue<string>("section_reference"));
                    if (section == null) { return false; }

                    section.AvailableChestCount = sectionData.GetValue<uint>("available_chest_count");

                    var capturedItemRef = sectionData.GetValue<string>("captured_item");
                    {
                        var itemDb = State?.Items;
                        var captureItem = itemDb?.ResolvePersistableItemReference(capturedItemRef);

                        if (!string.IsNullOrWhiteSpace(capturedItemRef) && captureItem == null) { return false; }

                        if (captureItem != null && !section.CaptureItem) { return false; }

                        section.CapturedItem = captureItem;
                    }
                }

                location.NoteTakingSite.PopulateWithJsonArray(locationData.GetValue<JArray>("notes"));

                var badgesData = locationData.GetValue<JObject>("badges");
                if (badgesData != null)
                {
                    foreach (var badge in badgesData.Properties())
                    {
                        var key = badge.Name;
                        var badgeData = badge.Value as JObject;
                        if (badgeData == null) { continue; }

                        var imagePath = badgeData.GetValue<string>("image");
                        var filter = badgeData.GetValue<string>("filter");
                        var ox = badgeData.GetValue<double>("ox", 0);
                        var oy = badgeData.GetValue<double>("oy", 0);

                        if (!string.IsNullOrEmpty(imagePath))
                        {
                            var imageRef =
                                ImageReference.FromPackRelativePath(State?.PackageInstance, imagePath, filter);
                            if (imageRef != null)
                            {
                                location.AddBadge(key, imageRef, null, ox, oy);
                            }
                        }
                    }
                }
            }

            var pinArray = locationDatabaseData.GetValue<JArray>("pinned_locations");
            if (pinArray != null)
            {
                foreach (string locationRef in pinArray)
                {
                    var location = ResolvePersistableLocationReference(locationRef);
                    if (location == null) { return false; }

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
        if (!_locationIndex.TryGetValue(location, out var idx))
        {
            throw new InvalidOperationException(
                "Cannot generate persistable reference for location that is not in the LocationDatabase");
        }

        return !string.IsNullOrWhiteSpace(location.Name) ? $"{idx}:{Uri.EscapeDataString(location.Name)}" : $"{idx}";
    }

    public Location ResolvePersistableLocationReference(string reference)
    {
        if (string.IsNullOrWhiteSpace(reference)) { return null; }

        var tokens = reference.Split([':'], StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length < 1) { return null; }

        var idx = -1;
        if (!int.TryParse(tokens[0], out idx) || idx < 0 || idx > (_allLocations.Count - 1)) { return null; }

        var location = _allLocations[idx];

        if (tokens.Length >= 2)
        {
            if (!string.Equals(Uri.UnescapeDataString(tokens[1]), location.Name, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }
        }

        return location;
    }

    #endregion
}
