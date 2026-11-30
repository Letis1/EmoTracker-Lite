using EmoTracker.Data.Abstracts;
using EmoTracker.Data.Items;
using EmoTracker.Data.Items.Schema.V1;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Sessions;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Data;

public class ItemDatabase : ICodeProvider
{
    internal TrackerState State { get; set; }

    readonly ObservableCollection<ITrackableItem> _items = [];
    readonly Dictionary<ITrackableItem, int> _itemIndex = [];

    readonly Dictionary<string, List<ITrackableItem>> _codeToProviders =
        new Dictionary<string, List<ITrackableItem>>(StringComparer.OrdinalIgnoreCase);

    readonly List<ITrackableItem> _dynamicCodeItems = [];
    List<ITrackableItem> _unindexedItems = [];
    bool _codeIndexBuilt = false;

    bool _codeIndexDirty = false;

    public IEnumerable<ITrackableItem> Items => _items;

    public ItemDatabase()
    {
    }

    public void Reset()
    {
        foreach (var item in _items)
        {
            item?.Dispose();
        }

        _items.Clear();
        _itemIndex.Clear();
        _codeToProviders.Clear();
        _dynamicCodeItems.Clear();
        _unindexedItems.Clear();
        _codeIndexBuilt = false;
    }

    public void BuildCodeIndex()
    {
        _codeToProviders.Clear();
        _dynamicCodeItems.Clear();
        _unindexedItems.Clear();

        foreach (var item in _items)
        {
            IndexItem(item);
        }

        _codeIndexBuilt = true;
        _codeIndexDirty = false;
    }

    void IndexItem(ITrackableItem item)
    {
        if (item is ItemBase itemBase)
        {
            var codes = itemBase.GetAllProvidedCodes();
            if (codes == null)
            {
                _dynamicCodeItems.Add(item);
            }
            else
            {
                foreach (var code in codes)
                {
                    var key = code;
                    if (!_codeToProviders.TryGetValue(key, out var list))
                    {
                        list = [];
                        _codeToProviders[key] = list;
                    }

                    list.Add(item);
                }
            }
        }
        else
        {
            _dynamicCodeItems.Add(item);
        }
    }

    public void InvalidateCodeIndex()
    {
        _codeIndexDirty = true;
    }

    void EnsureCodeIndex()
    {
        if (!_codeIndexBuilt || _codeIndexDirty)
        {
            BuildCodeIndex();
            return;
        }

        if (_unindexedItems.Count == 0) { return; }

        // Indexing calls into pack scripts, which may add items or look codes up.
        var pending = _unindexedItems;
        _unindexedItems = [];
        foreach (var item in pending)
        {
            IndexItem(item);
        }
    }

    public void ReindexItem(ITrackableItem item)
    {
        if (item == null) { return; }

        if (!_codeIndexBuilt || _codeIndexDirty || _unindexedItems.Contains(item)) { return; }

        foreach (var list in _codeToProviders.Values)
        {
            list.Remove(item);
        }

        _dynamicCodeItems.Remove(item);

        if (item is ItemBase itemBase)
        {
            var codes = itemBase.GetAllProvidedCodes();
            if (codes == null)
            {
                _dynamicCodeItems.Add(item);
            }
            else
            {
                foreach (var code in codes)
                {
                    if (string.IsNullOrEmpty(code)) { continue; }

                    if (!_codeToProviders.TryGetValue(code, out var list))
                    {
                        list = [];
                        _codeToProviders[code] = list;
                    }

                    list.Add(item);
                }
            }
        }
        else
        {
            _dynamicCodeItems.Add(item);
        }
    }

    public void RegisterItem(ITrackableItem item)
    {
        if (!_itemIndex.ContainsKey(item))
        {
            _itemIndex[item] = _items.Count;
            _items.Add(item);
            State?.RecordChange(item);
            _unindexedItems.Add(item);
        }
    }

    public bool LegacyLoad(GamePack package, TrackerState state)
    {
        return _items.Count > 0 || IncrementalLoad("items.json", package, true, state);
    }

    public bool IncrementalLoad(string path, GamePack package, bool legacy = false, TrackerState state = null)
    {
        var success = false;

        if (legacy)
        {
            State?.Scripts.OutputWarning("Loading legacy items");
        }
        else
        {
            State?.Scripts.Output("Loading Items: {0}", path);
        }

        using (new LoggingBlock(state?.Scripts))
        {
            try
            {
                using (new LocationDatabase.SuspendRefreshScope(state?.Locations))
                {
                    using (var stream = package.Open(path, state?.PackageInstance?.ActiveVariant)
                                        ?? throw new FileNotFoundException($"{path} is missing from the pack.", path))
                    {
                        foreach (var dto in V1ItemSchema.ParseItemList(stream))
                        {
                            ITrackableItem instance = ItemMaterializer.Materialize(dto, state);
                            if (instance == null) { continue; }

                            _itemIndex[instance] = _items.Count;
                            _items.Add(instance);
                            State?.RecordChange(instance);
                            _unindexedItems.Add(instance);
                        }
                    }

                    success = true;
                }
            }
            catch (Exception e)
            {
                State?.Scripts.OutputException(e);
            }
        }

        return success;
    }

    internal bool CodeIsProvided(string code)
    {
        EnsureCodeIndex();
        if (_codeIndexBuilt)
        {
            if (_codeToProviders.TryGetValue(code, out var indexed))
            {
                foreach (var item in indexed)
                {
                    if (item.ProvidesCode(code) > 0) { return true; }
                }
            }

            foreach (var item in _dynamicCodeItems)
            {
                if (item.ProvidesCode(code) > 0) { return true; }
            }

            return false;
        }

        foreach (var item in Items)
        {
            if (item.ProvidesCode(code) > 0) { return true; }
        }

        return false;
    }

    public object FindObjectForCode(string code)
    {
        return FindProvidingItemForCode(code);
    }

    public uint ProviderCountForCode(string code, out AccessibilityLevel maxAccessibilityLevel)
    {
        maxAccessibilityLevel = AccessibilityLevel.Normal;

        EnsureCodeIndex();
        if (_codeIndexBuilt)
        {
            uint count = 0;

            if (_codeToProviders.TryGetValue(code, out var indexed))
            {
                foreach (var item in indexed)
                {
                    count += item.ProvidesCode(code);
                }
            }

            foreach (var item in _dynamicCodeItems)
            {
                count += item.ProvidesCode(code);
            }

            return count;
        }

        {
            uint count = 0;
            foreach (var item in Items)
            {
                count += item.ProvidesCode(code);
            }

            return count;
        }
    }

    internal ITrackableItem FindProvidingItemForCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code)) { return null; }

        EnsureCodeIndex();
        if (_codeIndexBuilt)
        {
            if (_codeToProviders.TryGetValue(code, out var indexed))
            {
                foreach (var item in indexed)
                {
                    if (item.CanProvideCode(code)) { return item; }
                }
            }

            foreach (var item in _dynamicCodeItems)
            {
                if (item.CanProvideCode(code)) { return item; }
            }

            return null;
        }

        foreach (var item in Items)
        {
            if (item.CanProvideCode(code)) { return item; }
        }

        return null;
    }

    public ITrackableItem[] FindProvidingItemsForCode(string code)
    {
        List<ITrackableItem> found = [];

        if (string.IsNullOrWhiteSpace(code))
        {
            return [.. found];
        }

        EnsureCodeIndex();
        if (_codeIndexBuilt)
        {
            if (_codeToProviders.TryGetValue(code, out var indexed))
            {
                foreach (var item in indexed)
                {
                    if (item.CanProvideCode(code))
                    {
                        found.Add(item);
                    }
                }
            }

            foreach (var item in _dynamicCodeItems)
            {
                if (item.CanProvideCode(code))
                {
                    found.Add(item);
                }
            }

            return [.. found];
        }

        foreach (var item in Items)
        {
            if (item.CanProvideCode(code))
            {
                found.Add(item);
            }
        }

        return [.. found];
    }

    internal void Save(JObject root)
    {
        JArray itemDataArray = [];
        foreach (var item in _items)
        {
            var itemData = new JObject
            {
                ["item_reference"] = GetPersistableItemReference(item),
            };

            try
            {
                if (item.Save(itemData))
                {
                    itemDataArray.Add(itemData);
                }
            }
            catch (Exception e)
            {
                State?.Scripts.OutputException(e);
            }
        }

        if (itemDataArray.Count > 0)
        {
            root["item_database"] = itemDataArray;
        }
    }

    internal bool Load(JObject root)
    {
        var itemDataArray = root.GetValue<JArray>("item_database");
        if (itemDataArray != null)
        {
            foreach (JObject itemData in itemDataArray)
            {
                var item = ResolvePersistableItemReference(itemData.GetValue<string>("item_reference"));
                if (item == null)
                {
                    item = ResolvePersistableItemReference(itemData.GetValue<string>("item_reference"), true);
                    if (item != null)
                    {
                        State?.Scripts.OutputWarning(
                            "Item index consistency issue found (and allowed) for reference \"{0}\" while loading a save. Ensure that items are loaded/created in a consistent order.",
                            itemData.GetValue<string>("item_reference"));
                    }

                    if (item == null) { return false; }
                }

                if (!item.Load(itemData)) { return false; }
            }
        }

        return true;
    }

    public string GetPersistableItemReference(ITrackableItem item, bool allowAnyType = false)
    {
        if (!_itemIndex.TryGetValue(item, out var idx))
        {
            throw new InvalidOperationException(
                "Cannot generate persistable reference for item that is not in the ItemDatabase");
        }

        var jsonTypeTag = ItemTypeTags.DefaultTagFor(item.GetType());
        if (string.IsNullOrWhiteSpace(jsonTypeTag))
        {
            throw new InvalidOperationException(
                "Cannot generate persistable reference for item that does not provide at least one json type tag");
        }

        return !string.IsNullOrWhiteSpace(item.Name)
            ? $"{idx}:{(allowAnyType ? "*" : Uri.EscapeDataString(jsonTypeTag))}:{Uri.EscapeDataString(item.Name)}"
            : $"{idx}:{(allowAnyType ? "*" : Uri.EscapeDataString(jsonTypeTag))}";
    }

    ITrackableItem FindItemByName(string name)
    {
        foreach (var item in Items)
        {
            if (string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase)) { return item; }
        }

        return null;
    }

    public ITrackableItem ResolvePersistableItemReference(string reference, bool allowIndexMismatch = false)
    {
        if (string.IsNullOrWhiteSpace(reference)) { return null; }

        var tokens = reference.Split([':'], StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length < 2) { return null; }

        var idx = -1;
        if (!int.TryParse(tokens[0], out idx) || idx < 0 || idx > (_items.Count - 1)) { return null; }

        var item = _items[idx];

        if (!string.Equals(tokens[1], "*") &&
            !ItemTypeTags.SupportsTag(item.GetType(), Uri.UnescapeDataString(tokens[1])))
        {
            return null;
        }

        if (item != null && tokens.Length >= 3)
        {
            if (!string.Equals(Uri.UnescapeDataString(tokens[2]), item.Name, StringComparison.OrdinalIgnoreCase))
            {
                return allowIndexMismatch ? FindItemByName(Uri.UnescapeDataString(tokens[2])) : null;
            }
        }

        return item;
    }
}
