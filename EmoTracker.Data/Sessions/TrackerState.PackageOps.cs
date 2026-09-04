using EmoTracker.Core.DataModel;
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
            PackageInstance?.ActiveVariant != null ? PackageInstance.ActiveVariant.UniqueID : "none";

        public bool IsActivePackage(string uniqueId)
        {
            var pkg = PackageInstance?.GamePackage;
            if (pkg == null) return false;
            return string.Equals(pkg.UniqueID, uniqueId, StringComparison.Ordinal);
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

        public void ActivatePackage(IGamePackage package, IGamePackageVariant variant)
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
                    ApplicationSettings.Instance.LastActivePackage = package.UniqueID;
                    ApplicationSettings.Instance.LastActivePackageVariant = variant?.UniqueID;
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

        public void UpdatePackageInfoWithoutReload(IGamePackage package, IGamePackageVariant variant)
        {
            PackageInstance.Adopt(this, package, variant);
            NotifyPropertyChanged(nameof(ActiveVariantUID));
        }

        public bool SaveProgress(string path, Action<JObject> dataAction = null)
        {
            var root = SaveProgressToJObject(dataAction);
            if (root == null) return false;

            try
            {
                using (TextWriter textWriter = new StreamWriter(path))
                using (JsonTextWriter writer = new JsonTextWriter(textWriter))
                {
                    writer.Formatting = Formatting.Indented;
                    root.WriteTo(writer);
                }
                return true;
            }
            catch
            {
                if (Scripts?.NotificationService != null)
                {
                    Scripts.NotificationService.PushMarkdownNotification(Scripting.NotificationType.Error,
@"### Couldn't Save Progress

An error occurred while saving. This may be due to anti-virus/malware software protecting your chosen save directory over-aggressively.
* Ensure you have write permissions for the directory you chose
* Saving to a different location may work");
                }
            }

            return false;
        }

        public JObject SaveProgressToJObject(Action<JObject> dataAction = null)
        {
            var pi = PackageInstance;
            var pkg = pi?.GamePackage;
            if (pkg == null) return null;

            JObject root = new JObject();
            root["package_uid"] = pkg.UniqueID;
            if (pi.ActiveVariant != null)
                root["package_variant_uid"] = pi.ActiveVariant.UniqueID;
            root["package_version"] = pkg.Version.ToString();
            root["creation_time"] = DateTime.Now.ToString();
            root["ignore_all_logic"] = Settings.IgnoreAllLogic;
            root["display_all_locations"] = Settings.DisplayAllLocations;
            root["always_allow_chest_manipulation"] = Settings.AlwaysAllowClearing;
            root["auto_unpin_locations_on_clear"] = Settings.AutoUnpinLocationsOnClear;
            root["pin_locations_on_item_capture"] = Settings.PinLocationsOnItemCapture;

            Items.Save(root);
            Locations.Save(root);

            dataAction?.Invoke(root);
            return root;
        }

        public bool LoadProgress(string path, Action<JObject> dataAction = null)
        {
            try
            {
                Scripts?.Output("Loading save game \"{0}\"", path);
                ((global::EmoTracker.Core.DataModel.IScriptManager)Scripts)?.InvokeStandardCallback(StandardCallback.StartLoadingSaveFile);

                using (StreamReader reader = new StreamReader(path))
                {
                    JObject root = (JObject)JToken.ReadFrom(new JsonTextReader(reader));

                    string packageUID = root.GetValue<string>("package_uid");
                    string packageVariantUID = root.GetValue<string>("package_variant_uid");

                    Version packVersion;
                    Version.TryParse(root.GetValue<string>("package_version"), out packVersion);

                    IGamePackage package = PackageManager.Instance.FindInstalledPackage(packageUID);
                    if (package == null) return false;
                    if (package.Version != packVersion) return false;

                    IGamePackageVariant packageVariant = package.FindVariant(packageVariantUID);
                    if (!string.IsNullOrWhiteSpace(packageVariantUID) && packageVariant == null)
                        return false;

                    PackageInstance.Adopt(this, package, packageVariant);
                    PackageLoader.LoadInto(this, package, packageVariant, suspendPackReadyEvent: true);

                    if (!LoadProgressFromJObject(root)) return false;

                    dataAction?.Invoke(root);
                }
                return true;
            }
            catch (Exception ex)
            {
                Scripts?.OutputError("Error encountered while loading save game");
                Scripts?.OutputException(ex);
            }
            finally
            {
                ((global::EmoTracker.Core.DataModel.IScriptManager)Scripts)?.InvokeStandardCallback(StandardCallback.FinishLoadingSaveFile);
                ((global::EmoTracker.Core.DataModel.IScriptManager)Scripts)?.InvokeStandardCallback(StandardCallback.PackReady);

                Scripts?.Output("Finished loading save game \"{0}\"", path);
            }

            return false;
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
