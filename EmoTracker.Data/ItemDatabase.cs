using EmoTracker.Core;
using EmoTracker.Data.Items;
using EmoTracker.Data.Items.Definitions;
using EmoTracker.Data.Items.Schema.V1;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Scripting;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using EmoTracker.Data.Packages;

namespace EmoTracker.Data
{
    public class ItemDatabase : ICodeProvider
    {
        internal Sessions.TrackerState State { get; set; }

        ObservableCollection<ITrackableItem> mItems = new ObservableCollection<ITrackableItem>();
        Dictionary<ITrackableItem, int> mItemIndex = new Dictionary<ITrackableItem, int>();

        Dictionary<string, List<ITrackableItem>> mCodeToProviders = new Dictionary<string, List<ITrackableItem>>(StringComparer.OrdinalIgnoreCase);
        List<ITrackableItem> mDynamicCodeItems = new List<ITrackableItem>();
        List<ITrackableItem> mUnindexedItems = new List<ITrackableItem>();
        bool mCodeIndexBuilt = false;

        bool mCodeIndexDirty = false;

        public IEnumerable<ITrackableItem> Items
        {
            get { return mItems; }
        }

        public ItemDatabase()
        {
        }

        public void Reset()
        {
            foreach (var item in mItems)
            {
                if (item != null)
                    item.Dispose();
            }

            mItems.Clear();
            mItemIndex.Clear();
            mCodeToProviders.Clear();
            mDynamicCodeItems.Clear();
            mUnindexedItems.Clear();
            mCodeIndexBuilt = false;
        }

        public void BuildCodeIndex()
        {
            mCodeToProviders.Clear();
            mDynamicCodeItems.Clear();
            mUnindexedItems.Clear();

            foreach (var item in mItems)
            {
                IndexItem(item);
            }

            mCodeIndexBuilt = true;
            mCodeIndexDirty = false;
        }

        void IndexItem(ITrackableItem item)
        {
            if (item is ItemBase itemBase)
            {
                var codes = itemBase.GetAllProvidedCodes();
                if (codes == null)
                {
                    mDynamicCodeItems.Add(item);
                }
                else
                {
                    foreach (string code in codes)
                    {
                        string key = code;
                        if (!mCodeToProviders.TryGetValue(key, out var list))
                        {
                            list = new List<ITrackableItem>();
                            mCodeToProviders[key] = list;
                        }
                        list.Add(item);
                    }
                }
            }
            else
            {
                mDynamicCodeItems.Add(item);
            }
        }

        public void InvalidateCodeIndex()
        {
            mCodeIndexDirty = true;
        }

        void EnsureCodeIndex()
        {
            if (!mCodeIndexBuilt || mCodeIndexDirty)
            {
                BuildCodeIndex();
                return;
            }

            if (mUnindexedItems.Count == 0) return;

            // Indexing calls into pack scripts, which may add items or look codes up.
            List<ITrackableItem> pending = mUnindexedItems;
            mUnindexedItems = new List<ITrackableItem>();
            foreach (var item in pending)
            {
                IndexItem(item);
            }
        }

        public void ReindexItem(ITrackableItem item)
        {
            if (item == null) return;
            if (!mCodeIndexBuilt || mCodeIndexDirty || mUnindexedItems.Contains(item)) return;

            foreach (var list in mCodeToProviders.Values)
            {
                list.Remove(item);
            }
            mDynamicCodeItems.Remove(item);

            if (item is ItemBase itemBase)
            {
                var codes = itemBase.GetAllProvidedCodes();
                if (codes == null)
                {
                    mDynamicCodeItems.Add(item);
                }
                else
                {
                    foreach (string code in codes)
                    {
                        if (string.IsNullOrEmpty(code)) continue;
                        if (!mCodeToProviders.TryGetValue(code, out var list))
                        {
                            list = new List<ITrackableItem>();
                            mCodeToProviders[code] = list;
                        }
                        list.Add(item);
                    }
                }
            }
            else
            {
                mDynamicCodeItems.Add(item);
            }
        }

        public void RegisterItem(ITrackableItem item)
        {
            if (!mItemIndex.ContainsKey(item))
            {
                mItemIndex[item] = mItems.Count;
                mItems.Add(item);
                State?.RecordChange(item);
                mUnindexedItems.Add(item);
            }
        }

        public bool LegacyLoad(GamePack package, Sessions.TrackerState state)
        {
            if (mItems.Count > 0)
                return true;

            return IncrementalLoad("items.json", package, true, state);
        }

        public bool IncrementalLoad(string path, GamePack package, bool bLegacy = false, Sessions.TrackerState state = null)
        {
            bool bSuccess = false;

            if (bLegacy)
                this.State?.Scripts.OutputWarning("Loading legacy items");
            else
                this.State?.Scripts.Output("Loading Items: {0}", path);

            using (new LoggingBlock(state?.Scripts))
            {
                try
                {
                    using (new LocationDatabase.SuspendRefreshScope(state?.Locations))
                    {
                        using (Stream stream = package.Open(path, state?.PackageInstance?.ActiveVariant))
                        {
                            IReadOnlyList<ItemDefinition> definitions = V1ItemDefinitionReader.Read(stream);
                            foreach (ItemDefinition definition in definitions)
                            {
                                ITrackableItem instance = ItemMaterializer.Materialize(definition, state);
                                mItemIndex[instance] = mItems.Count;
                                mItems.Add(instance);
                                State?.RecordChange(instance);
                                mUnindexedItems.Add(instance);
                            }
                        }

                        bSuccess = true;
                    }
                }
                catch (Exception e)
                {
                    this.State?.Scripts.OutputException(e);
                }
            }

            return bSuccess;
        }

        internal bool CodeIsProvided(string code)
        {
            EnsureCodeIndex();
            if (mCodeIndexBuilt)
            {
                if (mCodeToProviders.TryGetValue(code, out var indexed))
                {
                    foreach (var item in indexed)
                    {
                        if (item.ProvidesCode(code) > 0)
                            return true;
                    }
                }

                foreach (var item in mDynamicCodeItems)
                {
                    if (item.ProvidesCode(code) > 0)
                        return true;
                }

                return false;
            }

            foreach (ITrackableItem item in Items)
            {
                if (item.ProvidesCode(code) > 0)
                    return true;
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
            if (mCodeIndexBuilt)
            {
                uint nCount = 0;

                if (mCodeToProviders.TryGetValue(code, out var indexed))
                {
                    foreach (var item in indexed)
                        nCount += item.ProvidesCode(code);
                }

                foreach (var item in mDynamicCodeItems)
                    nCount += item.ProvidesCode(code);

                return nCount;
            }

            {
                uint nCount = 0;
                foreach (ITrackableItem item in Items)
                    nCount += item.ProvidesCode(code);
                return nCount;
            }
        }

        internal ITrackableItem FindProvidingItemForCode(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
                return null;

            EnsureCodeIndex();
            if (mCodeIndexBuilt)
            {
                if (mCodeToProviders.TryGetValue(code, out var indexed))
                {
                    foreach (var item in indexed)
                    {
                        if (item.CanProvideCode(code))
                            return item;
                    }
                }

                foreach (var item in mDynamicCodeItems)
                {
                    if (item.CanProvideCode(code))
                        return item;
                }

                return null;
            }

            foreach (ITrackableItem item in Items)
            {
                if (item.CanProvideCode(code))
                    return item;
            }

            return null;
        }

        public ITrackableItem[] FindProvidingItemsForCode(string code)
        {
            List<ITrackableItem> found = new List<ITrackableItem>();

            if (string.IsNullOrWhiteSpace(code))
                return found.ToArray();

            EnsureCodeIndex();
            if (mCodeIndexBuilt)
            {
                if (mCodeToProviders.TryGetValue(code, out var indexed))
                {
                    foreach (var item in indexed)
                    {
                        if (item.CanProvideCode(code))
                            found.Add(item);
                    }
                }

                foreach (var item in mDynamicCodeItems)
                {
                    if (item.CanProvideCode(code))
                        found.Add(item);
                }

                return found.ToArray();
            }

            foreach (ITrackableItem item in Items)
            {
                if (item.CanProvideCode(code))
                    found.Add(item);
            }

            return found.ToArray();
        }

        internal void Save(JObject root)
        {
            JArray itemDataArray = new JArray();
            foreach (ITrackableItem item in mItems)
            {
                JObject itemData = new JObject();
                itemData["item_reference"] = GetPersistableItemReference(item);

                try
                {
                    if (item.Save(itemData))
                        itemDataArray.Add(itemData);
                }
                catch (Exception e)
                {
                    this.State?.Scripts.OutputException(e);
                }
            }

            if (itemDataArray.Count > 0)
                root["item_database"] = itemDataArray;
        }

        internal bool Load(JObject root)
        {
            JArray itemDataArray = root.GetValue<JArray>("item_database");
            if (itemDataArray != null)
            {
                foreach (JObject itemData in itemDataArray)
                {
                    ITrackableItem item = ResolvePersistableItemReference(itemData.GetValue<string>("item_reference"));
                    if (item == null)
                    {
                        item = ResolvePersistableItemReference(itemData.GetValue<string>("item_reference"), true);
                        if (item != null)
                        {
                            this.State?.Scripts.OutputWarning("Item index consistency issue found (and allowed) for reference \"{0}\" while loading a save. Ensure that items are loaded/created in a consistent order.", itemData.GetValue<string>("item_reference"));
                        }

                        if (item == null)
                            return false;
                    }

                    if (!item.Load(itemData))
                        return false;
                }
            }

            return true;
        }

        public string GetPersistableItemReference(ITrackableItem item, bool allowAnyType = false)
        {
            if (!mItemIndex.TryGetValue(item, out int idx))
                throw new InvalidOperationException("Cannot generate persistable reference for item that is not in the ItemDatabase");

            string jsonTypeTag = ItemTypeTags.DefaultTagFor(item.GetType());
            if (string.IsNullOrWhiteSpace(jsonTypeTag))
                throw new InvalidOperationException("Cannot generate persistable reference for item that does not provide at least one json type tag");

            if (!string.IsNullOrWhiteSpace(item.Name))
                return string.Format("{0}:{1}:{2}", idx, allowAnyType ? "*" : Uri.EscapeDataString(jsonTypeTag), Uri.EscapeDataString(item.Name));
            else
                return string.Format("{0}:{1}", idx, allowAnyType ? "*" : Uri.EscapeDataString(jsonTypeTag));
        }

        private ITrackableItem FindItemByName(string name)
        {
            foreach (ITrackableItem item in Items)
            {
                if (string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return item;
                }
            }

            return null;
        }

        public ITrackableItem ResolvePersistableItemReference(string reference, bool allowIndexMismatch = false)
        {
            if (string.IsNullOrWhiteSpace(reference))
                return null;

            string[] tokens = reference.Split(new char[] { ':' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length < 2)
                return null;

            int idx = -1;
            if (!int.TryParse(tokens[0], out idx) || idx < 0 || idx > (mItems.Count - 1))
                return null;

            ITrackableItem item = mItems[idx];

            if (!string.Equals(tokens[1], "*") && !ItemTypeTags.SupportsTag(item.GetType(), Uri.UnescapeDataString(tokens[1])))
                return null;

            if (item != null && tokens.Length >= 3)
            {
                if (!string.Equals(Uri.UnescapeDataString(tokens[2]), item.Name, StringComparison.OrdinalIgnoreCase))
                {
                    if (allowIndexMismatch)
                    {
                        return FindItemByName(Uri.UnescapeDataString(tokens[2]));
                    }
                    
                    return null;
                }
            }

            return item;
        }
    }
}
