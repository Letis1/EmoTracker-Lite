using EmoTracker.Data.JSON;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Packages;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using System.Linq;

namespace EmoTracker.Data.Sessions
{
    public sealed partial class TrackerState
    {
        public string ActiveVariantUID =>
            PackageInstance?.ActiveVariant != null ? PackageInstance.ActiveVariant.UniqueId : "none";

        public bool IsActivePackage(string uniqueId)
        {
            var pkg = PackageInstance?.GamePackage;
            if (pkg == null) return false;
            return string.Equals(pkg.UniqueId, uniqueId, StringComparison.Ordinal);
        }

        string mDisabledImageFilterSpec = "grayscale, dim";
        public string DisabledImageFilterSpec
        {
            get => mDisabledImageFilterSpec;
            set { SetProperty(ref mDisabledImageFilterSpec, value); }
        }

        bool mAllowResize = true;
        public bool AllowResize
        {
            get => mAllowResize;
            set { SetProperty(ref mAllowResize, value); }
        }

        bool mbReloadInProgress;

        public void Reload()
        {
            if (mbReloadInProgress) return;
            mbReloadInProgress = true;
            try
            {
                var pi = PackageInstance;
                PackageLoader.LoadInto(this, pi?.GamePackage, pi?.ActiveVariant);
            }
            finally
            {
                mbReloadInProgress = false;
            }
        }

        public void ActivatePackage(GamePack package, PackVariant variant)
        {
            if (mbReloadInProgress) return;
            mbReloadInProgress = true;
            try
            {
                if (package != null && variant != null
                    && !package.AvailableVariants.Contains(variant))
                {
                    variant = null;
                }

                if (package != null)
                {
                    ApplicationSettings.Instance.LastActivePackage = package.UniqueId;
                    ApplicationSettings.Instance.LastActivePackageVariant = variant?.UniqueId;
                }
                else
                {
                    ApplicationSettings.Instance.LastActivePackageVariant = null;
                }

                PackageInstance.Adopt(this, package, variant);

                PackageManager.Instance.RefreshActiveState();
                NotifyPropertyChanged(nameof(ActiveVariantUID));

                PackageLoader.LoadInto(this, package, variant);
            }
            finally
            {
                mbReloadInProgress = false;
            }
        }

        public void UpdatePackageInfoWithoutReload(GamePack package, PackVariant variant)
        {
            PackageInstance.Adopt(this, package, variant);
            NotifyPropertyChanged(nameof(ActiveVariantUID));
        }

        public bool SaveProgress(string path, Action<JObject> dataAction = null)
        {
            var root = SaveProgressToJObject(dataAction);
            if (root == null) return false;

            using (TextWriter textWriter = new StreamWriter(path))
            using (JsonTextWriter writer = new JsonTextWriter(textWriter))
            {
                writer.Formatting = Formatting.Indented;
                root.WriteTo(writer);
            }
            return true;
        }

        public JObject SaveProgressToJObject(Action<JObject> dataAction = null)
        {
            var pi = PackageInstance;
            var pkg = pi?.GamePackage;
            if (pkg == null) return null;

            JObject root = new JObject();
            root["package_uid"] = pkg.UniqueId;
            if (pi.ActiveVariant != null)
                root["package_variant_uid"] = pi.ActiveVariant.UniqueId;
            root["package_version"] = pkg.Version.ToString();
            root["creation_time"] = DateTime.Now.ToString();
            root["ignore_all_logic"] = Settings.IgnoreAllLogic;
            root["display_all_locations"] = Settings.DisplayAllLocations;
            root["always_allow_chest_manipulation"] = Settings.AlwaysAllowClearing;
            root["auto_unpin_locations_on_clear"] = Settings.AutoUnpinLocationsOnClear;
            root["pin_locations_on_item_capture"] = Settings.PinLocationsOnItemCapture;

            Items.Save(root);
            Locations.Save(root);
            root["tracker_notes"] = NoteTakingSite.AsJsonArray() ?? new JArray();

            dataAction?.Invoke(root);
            return root;
        }

        public bool LoadProgressFromJObject(JObject root)
        {
            if (root == null) return false;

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
}
