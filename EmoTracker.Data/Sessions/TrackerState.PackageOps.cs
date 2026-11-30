using EmoTracker.Data.Abstracts;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Locations;
using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Data.Sessions;

public sealed partial class TrackerState
{
    internal const string StandardItemCaptureLayout = "tracker_capture_item";
    internal string DefaultItemCaptureLayout { get; set; } = StandardItemCaptureLayout;

    public string ActiveVariantUid =>
        PackageInstance?.ActiveVariant != null ? PackageInstance.ActiveVariant.UniqueId : "none";

    public bool IsActivePackage(string uniqueId)
    {
        var pkg = PackageInstance?.GamePackage;
        return pkg != null && string.Equals(pkg.UniqueId, uniqueId, StringComparison.Ordinal);
    }

    public string DisabledImageFilterSpec
    {
        get;
        set => SetProperty(ref field, value);
    } = "grayscale, dim";

    public bool AllowResize
    {
        get;
        set => SetProperty(ref field, value);
    } = true;

    public bool SaveProgress(string path)
    {
        var root = SaveProgressToJObject();
        if (root == null) { return false; }

        using (TextWriter textWriter = new StreamWriter(path))
        using (var writer = new JsonTextWriter(textWriter))
        {
            writer.Formatting = Formatting.Indented;
            root.WriteTo(writer);
        }

        return true;
    }

    public JObject SaveProgressToJObject()
    {
        var pi = PackageInstance;
        var pkg = pi?.GamePackage;
        if (pkg == null) { return null; }

        var root = new JObject
        {
            ["package_uid"] = pkg.UniqueId,
        };
        if (pi.ActiveVariant != null)
        {
            root["package_variant_uid"] = pi.ActiveVariant.UniqueId;
        }

        root["package_version"] = pkg.Version.ToString();
        root["creation_time"] = DateTime.Now.ToString();
        root["ignore_all_logic"] = Settings.IgnoreAllLogic;
        root["display_all_locations"] = Settings.DisplayAllLocations;
        root["always_allow_chest_manipulation"] = Settings.AlwaysAllowClearing;
        root["auto_unpin_locations_on_clear"] = Settings.AutoUnpinLocationsOnClear;
        root["pin_locations_on_item_capture"] = Settings.PinLocationsOnItemCapture;

        Items.Save(root);
        Locations.Save(root);
        root["tracker_notes"] = NoteTakingSite.AsJsonArray() ?? [];

        return root;
    }

    public bool LoadProgressFromJObject(JObject root)
    {
        if (root == null) { return false; }

        try
        {
            bool restored;

            // Restoring one item sweeps accessibility across every
            // location, and so does each settings assignment. Suspending
            // collapses them into the single sweep below.
            using (new LocationDatabase.SuspendRefreshScope(Locations))
            {
                restored = Items.Load(root) && Locations.Load(root);
                if (restored)
                {
                    Settings.IgnoreAllLogic = root.GetValue<bool>("ignore_all_logic", false);
                    Settings.DisplayAllLocations = root.GetValue<bool>("display_all_locations", false);
                    Settings.AlwaysAllowClearing = root.GetValue<bool>("always_allow_chest_manipulation", false);
                    Settings.AutoUnpinLocationsOnClear = root.GetValue<bool>("auto_unpin_locations_on_clear", true);
                    Settings.PinLocationsOnItemCapture = root.GetValue<bool>("pin_locations_on_item_capture", true);
                    NoteTakingSite.PopulateWithJsonArray(root.GetValue<JArray>("tracker_notes"));
                }
            }

            Locations.RefreshAccessibility();
            return restored;
        }
        catch (Exception ex)
        {
            Scripts?.OutputError("Error encountered while restoring saved tracker state");
            Scripts?.OutputException(ex);
            return false;
        }
    }

    public object FindObjectForCode(string code)
    {
        var provider = ResolveCodeProvider(ref code);
        return provider?.FindObjectForCode(code);
    }

    public uint ProviderCountForCode(string code, out AccessibilityLevel maxAccessibility)
    {
        var provider = ResolveCodeProvider(ref code);
        if (provider == null)
        {
            maxAccessibility = AccessibilityLevel.None;
            return 0;
        }

        return provider.ProviderCountForCode(code, out maxAccessibility);
    }

    ICodeProvider ResolveCodeProvider(ref string code)
    {
        if (code.StartsWith("@"))
        {
            code = code.Substring(1);
            return Locations;
        }

        if (code.StartsWith("$"))
        {
            code = code.Substring(1);
            return Scripts;
        }

        return Items;
    }
}
