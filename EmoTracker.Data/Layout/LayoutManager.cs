using EmoTracker.Core;
using EmoTracker.Data.Layout.Definitions;
using System;
using System.Collections.Generic;
using System.IO;
using EmoTracker.Data.Packages;

namespace EmoTracker.Data.Layout
{
    public class LayoutManager : ObservableObject
    {
        internal Sessions.TrackerState State { get; set; }

        Dictionary<string, LayoutItem> mUidToLayoutItem = new Dictionary<string, LayoutItem>();
        Dictionary<string, Layout> mKeyToLayout = new Dictionary<string, Layout>();

        public IEnumerable<Layout> AllLayouts => mKeyToLayout.Values;

        public Layout FindLayout(string key)
        {
            Layout result = null;
            if (key != null && mKeyToLayout.TryGetValue(key, out result))
                return result;

            return null;
        }

        public LayoutItem FindElement(string uid)
        {
            LayoutItem result = null;
            if (mUidToLayoutItem.TryGetValue(uid, out result))
                return result;

            return null;
        }

        public void Clear()
        {
            mUidToLayoutItem.Clear();

            foreach (var layout in mKeyToLayout.Values)
            {
                layout.Dispose();
            }

            mKeyToLayout.Clear();
        }

        public bool IncrementalLoad(string path, GamePack package)
        {
            this.State?.Scripts.Output("Loading Layouts: {0}", path);
            using (new LoggingBlock(this.State?.Scripts))
            {
                return LoadLayouts(path, package);
            }
        }

        // Runs after the pack's scripts, so it only fills in what they did not add.
        public void LoadLegacyFallbacks(GamePack package)
        {
            if (package == null) { return; }

            if (FindLayout("tracker_default") == null
                && FindLayout("tracker_horizontal") == null
                && FindLayout("tracker_vertical") == null)
            {
                this.State?.Scripts.OutputWarning("Loading legacy layout data");
                using (new LoggingBlock(this.State?.Scripts))
                {
                    LoadLayouts("tracker_layout.json", package, "layouts");
                }
            }

            if (FindLayout("tracker_broadcast") == null)
            {
                this.State?.Scripts.OutputWarning("Loading legacy broadcast layout data");
                using (new LoggingBlock(this.State?.Scripts))
                {
                    LoadLegacyBroadcast(package);
                }
            }
        }

        void LoadLegacyBroadcast(GamePack package)
        {
            try
            {
                using (Stream s = package.Open("broadcast_layout.json", this.State?.PackageInstance?.ActiveVariant))
                {
                    if (s == null)
                    {
                        this.State?.Scripts.Output("File not found");
                        return;
                    }

                    Layout layout = new Layout();
                    layout.OwnerState = this.State;
                    if (layout.Load(s, package))
                    {
                        mKeyToLayout["tracker_broadcast"] = layout;
                        State?.RecordLayout(layout);
                    }
                }
            }
            catch (Exception e)
            {
                this.State?.Scripts.OutputException(e);
            }
        }

        bool LoadLayouts(string path, GamePack package, string rootProperty = null)
        {
            try
            {
                string json;
                using (Stream s = package.Open(path, this.State?.PackageInstance?.ActiveVariant))
                {
                    if (s == null)
                    {
                        this.State?.Scripts.Output("File not found");
                        return true;
                    }

                    using (StreamReader reader = new StreamReader(s))
                    {
                        json = reader.ReadToEnd();
                    }
                }

                var definitions = rootProperty != null
                    ? LayoutDefinitionReader.ReadNestedLayouts(json, rootProperty)
                    : LayoutDefinitionReader.ReadLayouts(json);

                foreach (var entry in definitions)
                {
                    if (mKeyToLayout.ContainsKey(entry.Key))
                        continue;

                    Layout layout = new Layout();
                    layout.OwnerState = this.State;
                    layout.Load(entry.Value, package);

                    if (layout.Root != null)
                    {
                        mKeyToLayout[entry.Key] = layout;
                        State?.RecordLayout(layout);
                    }
                }

                return true;
            }
            catch (Exception e)
            {
                this.State?.Scripts.OutputException(e);
                return false;
            }
        }

        internal void RegisterLayoutItemForUID(string uid, LayoutItem layoutItem)
        {
            if (!string.IsNullOrWhiteSpace(uid))
            {
                if (layoutItem != null)
                    mUidToLayoutItem[uid] = layoutItem;
            }
        }
    }
}
