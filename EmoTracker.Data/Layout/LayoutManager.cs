using EmoTracker.Core;
using EmoTracker.Data.Layout.Schema;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Sessions;
using System;
using System.Collections.Generic;
using System.IO;

namespace EmoTracker.Data.Layout;

public class LayoutManager : ObservableObject
{
    internal TrackerState State { get; set; }

    readonly Dictionary<string, LayoutItem> _uidToLayoutItem = [];
    readonly Dictionary<string, Layout> _keyToLayout = [];

    public IEnumerable<Layout> AllLayouts => _keyToLayout.Values;

    public Layout FindLayout(string key)
    {
        Layout result = null;
        return key != null && _keyToLayout.TryGetValue(key, out result) ? result : null;
    }

    public LayoutItem FindElement(string uid)
    {
        LayoutItem result = null;
        return _uidToLayoutItem.TryGetValue(uid, out result) ? result : null;
    }

    public void Clear()
    {
        _uidToLayoutItem.Clear();

        foreach (var layout in _keyToLayout.Values)
        {
            layout.Dispose();
        }

        _keyToLayout.Clear();
    }

    public bool IncrementalLoad(string path, GamePack package)
    {
        State?.Scripts.Output("Loading Layouts: {0}", path);
        using (new LoggingBlock(State?.Scripts))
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
            State?.Scripts.OutputWarning("Loading legacy layout data");
            using (new LoggingBlock(State?.Scripts))
            {
                LoadLayouts("tracker_layout.json", package, "layouts");
            }
        }

        if (FindLayout("tracker_broadcast") == null)
        {
            State?.Scripts.OutputWarning("Loading legacy broadcast layout data");
            using (new LoggingBlock(State?.Scripts))
            {
                LoadLegacyBroadcast(package);
            }
        }
    }

    void LoadLegacyBroadcast(GamePack package)
    {
        try
        {
            using (var s = package.Open("broadcast_layout.json", State?.PackageInstance?.ActiveVariant))
            {
                if (s == null)
                {
                    State?.Scripts.Output("File not found");
                    return;
                }

                var layout = new Layout();
                layout.OwnerState = State;
                if (layout.Load(s, package))
                {
                    _keyToLayout["tracker_broadcast"] = layout;
                    State?.RecordLayout(layout);
                }
            }
        }
        catch (Exception e)
        {
            State?.Scripts.OutputException(e);
        }
    }

    bool LoadLayouts(string path, GamePack package, string rootProperty = null)
    {
        try
        {
            string json;
            using (var s = package.Open(path, State?.PackageInstance?.ActiveVariant))
            {
                if (s == null)
                {
                    State?.Scripts.Output("File not found");
                    return true;
                }

                using (var reader = new StreamReader(s))
                {
                    json = reader.ReadToEnd();
                }
            }

            var layouts = rootProperty != null
                ? LayoutSchema.ParseNestedLayouts(json, rootProperty)
                : LayoutSchema.ParseLayouts(json);

            foreach (var entry in layouts)
            {
                if (entry.Value == null || _keyToLayout.ContainsKey(entry.Key)) { continue; }

                var layout = new Layout();
                layout.OwnerState = State;
                layout.Load(entry.Value, package);

                if (layout.Root != null)
                {
                    _keyToLayout[entry.Key] = layout;
                    State?.RecordLayout(layout);
                }
            }

            return true;
        }
        catch (Exception e)
        {
            State?.Scripts.OutputException(e);
            return false;
        }
    }

    internal void RegisterLayoutItemForUid(string uid, LayoutItem layoutItem)
    {
        if (!string.IsNullOrWhiteSpace(uid))
        {
            if (layoutItem != null)
            {
                _uidToLayoutItem[uid] = layoutItem;
            }
        }
    }
}
