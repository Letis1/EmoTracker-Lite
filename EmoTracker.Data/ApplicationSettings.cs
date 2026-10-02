using EmoTracker.Core;
using EmoTracker.Data.JSON;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace EmoTracker.Data
{
    public class ApplicationSettings : ObservableSingleton<ApplicationSettings>
    {
        readonly Dictionary<string, string> mProviderSettings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public string GetProviderSetting(string key, string defaultValue = null)
        {
            if (mProviderSettings.TryGetValue(key, out var value))
                return value;
            return defaultValue;
        }

        public void SetProviderSetting(string key, string value)
        {
            if (value == null)
                mProviderSettings.Remove(key);
            else
                mProviderSettings[key] = value;
            WriteSettings();
        }

        double mInitialX = double.NaN;
        double mInitialY = double.NaN;
        double mInitialWidth = -1.0;
        double mInitialHeight = -1.0;
        bool mbInitialMaximized = false;
        double mNDIFrameRate = 30.0;
        int mNDIOutputScale = 1;
        bool mbAlwaysOnTop = false;
        bool mbPromptOnRefreshClose = false;

        bool mbSeedDisplayAllLocations = Sessions.SessionSettings.DefaultDisplayAllLocations;
        bool mbSeedIgnoreAllLogic = Sessions.SessionSettings.DefaultIgnoreAllLogic;
        bool mbSeedAutoUnpinLocationsOnClear = Sessions.SessionSettings.DefaultAutoUnpinLocationsOnClear;
        bool mbSeedAlwaysAllowClearing = Sessions.SessionSettings.DefaultAlwaysAllowClearing;
        bool mbSeedPinLocationsOnItemCapture = Sessions.SessionSettings.DefaultPinLocationsOnItemCapture;

        internal void SeedIntoSession(Sessions.SessionSettings target)
        {
            if (target == null) return;
            target.IgnoreAllLogic = mbSeedIgnoreAllLogic;
            target.DisplayAllLocations = mbSeedDisplayAllLocations;
            target.AlwaysAllowClearing = mbSeedAlwaysAllowClearing;
            target.AutoUnpinLocationsOnClear = mbSeedAutoUnpinLocationsOnClear;
            target.PinLocationsOnItemCapture = mbSeedPinLocationsOnItemCapture;
        }

        // Defaults for new sessions. The UI asks the tracker to change the active session.
        public bool IgnoreAllLogic
        {
            get { return mbSeedIgnoreAllLogic; }
            set
            {
                SetProperty(ref mbSeedIgnoreAllLogic, value);
            }
        }

        public bool AutoUnpinLocationsOnClear
        {
            get { return mbSeedAutoUnpinLocationsOnClear; }
            set
            {
                SetProperty(ref mbSeedAutoUnpinLocationsOnClear, value);
            }
        }

        public bool AlwaysAllowClearing
        {
            get { return mbSeedAlwaysAllowClearing; }
            set
            {
                SetProperty(ref mbSeedAlwaysAllowClearing, value);
            }
        }

        public bool PinLocationsOnItemCapture
        {
            get { return mbSeedPinLocationsOnItemCapture; }
            set
            {
                SetProperty(ref mbSeedPinLocationsOnItemCapture, value);
            }
        }

        public bool DisplayAllLocations
        {
            get { return mbSeedDisplayAllLocations; }
            set
            {
                SetProperty(ref mbSeedDisplayAllLocations, value);
            }
        }

        bool mbFastTooltips = false;
        public bool FastToolTips
        {
            get { return mbFastTooltips; }
            set { SetProperty(ref mbFastTooltips, value); }
        }

        bool mbSupportLua53VersionChecks = true;
        public bool SupportLua53VersionChecks
        {
            get { return mbSupportLua53VersionChecks; }
            set { SetProperty(ref mbSupportLua53VersionChecks, value); }
        }

        bool _refreshPackageCatalogOnStartup;

        public bool RefreshPackageCatalogOnStartup
        {
            get => _refreshPackageCatalogOnStartup;
            set => SetProperty(ref _refreshPackageCatalogOnStartup, value);
        }

        string mServiceBaseURL = "https://emotracker-community.github.io/EmoTracker-Service/service/";
        string mLastActivePackage;
        string mLastActivePackageVariant;
        string mCommandLinePackage;
        string mCommandLinePackageVariant;
        bool mNoAsyncImages;

        ObservableCollection<string> mPackageRepositories = new ObservableCollection<string>();

        public double InitialX
        {
            get { return mInitialX; }
            set { SetProperty(ref mInitialX, value); }
        }

        public double InitialY
        {
            get { return mInitialY; }
            set { SetProperty(ref mInitialY, value); }
        }

        public double InitialWidth
        {
            get { return mInitialWidth; }
            set { SetProperty(ref mInitialWidth, value); }
        }

        public double InitialHeight
        {
            get { return mInitialHeight; }
            set { SetProperty(ref mInitialHeight, value); }
        }

        public bool InitialMaximized
        {
            get { return mbInitialMaximized; }
            set { SetProperty(ref mbInitialMaximized, value); }
        }

        public bool AlwaysOnTop
        {
            get { return mbAlwaysOnTop; }
            set { SetProperty(ref mbAlwaysOnTop, value); }
        }

        public bool PromptOnRefreshClose
        {
            get { return mbPromptOnRefreshClose; }
            set { SetProperty(ref mbPromptOnRefreshClose, value); }
        }

        public string ServiceBaseURL
        {
            get { return mServiceBaseURL; }
            set { SetProperty(ref mServiceBaseURL, value); }
        }

        public string LastActivePackage
        {
            get { return mLastActivePackage; }
            set { SetProperty(ref mLastActivePackage, value); }
        }

        public string LastActivePackageVariant
        {
            get { return mLastActivePackageVariant; }
            set { SetProperty(ref mLastActivePackageVariant, value); }
        }

        public string CommandLinePackage
        {
            get { return mCommandLinePackage;  }
            set { SetProperty(ref mCommandLinePackage, value); }
        }

        public string CommandLinePackageVariant
        {
            get { return mCommandLinePackageVariant; }
            set { SetProperty(ref mCommandLinePackageVariant, value); }
        }

        public bool NoAsyncImages
        {
            get { return mNoAsyncImages; }
            set { SetProperty(ref mNoAsyncImages, value); }
        }
        public double NdiFrameRate
        {
            get { return mNDIFrameRate; }
            set { SetProperty(ref mNDIFrameRate, Math.Max(value, 1.0)); }
        }
        public int NdiOutputScale
        {
            get { return mNDIOutputScale; }
            set { SetProperty(ref mNDIOutputScale, Math.Max(value, 1)); }
        }

        public IEnumerable<string> AdditionalRepositories
        {
            get { return mPackageRepositories; }
        }

        public ApplicationSettings()
        {
            LoadSettings();

            this.PropertyChanged += LocalPropertyChanged;
            mPackageRepositories.CollectionChanged += RepositoriesModified;
        }

        private void RepositoriesModified(object sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
        }

        private void LocalPropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            WriteSettings();
        }

        string SettingsPath => Path.Combine(UserDirectory.Path, "application_settings.json");

        private void LoadSettings()
        {
            try
            {
                string path = SettingsPath;
                if (File.Exists(path))
                {
                    JsonElement root = JsonValues.ParseObject(File.ReadAllText(path));

                    InitialX = root.DoubleProperty("initial_x", double.NaN);
                    InitialY = root.DoubleProperty("initial_y", double.NaN);
                    InitialWidth = root.DoubleProperty("initial_width", -1.0);
                    InitialHeight = root.DoubleProperty("initial_height", -1.0);
                    InitialMaximized = root.BoolProperty("initial_maximized", false);
                    NdiFrameRate = root.DoubleProperty("ndi_frame_rate", 30.0);
                    NdiOutputScale = root.IntProperty("ndi_output_scale", 1);
                    AlwaysOnTop = root.BoolProperty("always_on_top", false);
                    PromptOnRefreshClose = root.BoolProperty("prompt_on_refresh_close", false);
                    LastActivePackage = root.StringProperty("last_active_package");
                    LastActivePackageVariant = root.StringProperty("last_active_package_variant");
                    ServiceBaseURL = root.StringProperty("service_base_url", ServiceBaseURL);

                    IgnoreAllLogic = root.BoolProperty("tracking_ignore_all_logic", false);
                    AlwaysAllowClearing = root.BoolProperty("tracking_always_allow_clearing_locations", false);
                    DisplayAllLocations = root.BoolProperty("tracking_display_all_locations", false);
                    AutoUnpinLocationsOnClear = root.BoolProperty("tracking_auto_unpin_locations_on_clear", true);
                    PinLocationsOnItemCapture = root.BoolProperty("tracking_pin_locations_on_item_capture", true);

                    FastToolTips = root.BoolProperty("assistance_fast_tool_tips", false);
                    SupportLua53VersionChecks = root.BoolProperty("lua_support_53_version_checks", true);
                    RefreshPackageCatalogOnStartup = root.BoolProperty(
                        "refresh_package_catalog_on_startup",
                        fallback: false);

                    if (root.ArrayProperty("package_repositories") is JsonElement repositories)
                    {
                        foreach (JsonElement entry in repositories.EnumerateArray())
                        {
                            string url = entry.ValueKind == JsonValueKind.String ? entry.GetString() : null;
                            if (!string.IsNullOrWhiteSpace(url) && !mPackageRepositories.Contains(url, StringComparer.OrdinalIgnoreCase))
                                mPackageRepositories.Add(url);
                        }
                    }

                    if (root.ObjectProperty("provider_settings") is JsonElement providerSettings)
                    {
                        foreach (JsonProperty setting in providerSettings.EnumerateObject())
                        {
                            if (setting.Value.ValueKind == JsonValueKind.String)
                                mProviderSettings[setting.Name] = setting.Value.GetString();
                        }
                    }
                }

                string[] cargs = Environment.GetCommandLineArgs();
                for(int n = 0; n < cargs.Length; n++)
                {
                    if (String.Equals(cargs[n], "--pack"))
                    {
                        n++;
                        if (n > cargs.Length-1)
                            { break; }

                        CommandLinePackage = cargs[n];
                    }
                    if (String.Equals(cargs[n], "--variant"))
                    {
                        n++;
                        if (n > cargs.Length - 1)
                        { break; }

                        CommandLinePackageVariant = cargs[n];
                    }

                    if (String.Equals(cargs[n], "--no-async-images"))
                    {
                        NoAsyncImages = true;
                    }
                }
            }
            catch
            {
            }
        }

        private void WriteSettings()
        {
            try
            {
                using FileStream stream = File.Open(SettingsPath, FileMode.Create);
                using Utf8JsonWriter writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });

                writer.WriteStartObject();

                if (!double.IsNaN(InitialX))
                    writer.WriteNumber("initial_x", InitialX);

                if (!double.IsNaN(InitialY))
                    writer.WriteNumber("initial_y", InitialY);

                if (InitialWidth >= 0.0)
                    writer.WriteNumber("initial_width", InitialWidth);

                if (InitialHeight >= 0.0)
                    writer.WriteNumber("initial_height", InitialHeight);

                writer.WriteBoolean("initial_maximized", InitialMaximized);

                if (NdiFrameRate > 1.0)
                    writer.WriteNumber("ndi_frame_rate", NdiFrameRate);

                if (NdiOutputScale > 1)
                    writer.WriteNumber("ndi_output_scale", NdiOutputScale);

                writer.WriteBoolean("always_on_top", AlwaysOnTop);
                writer.WriteBoolean("prompt_on_refresh_close", PromptOnRefreshClose);

                if (!string.IsNullOrWhiteSpace(ServiceBaseURL))
                    writer.WriteString("service_base_url", ServiceBaseURL);

                if (!string.IsNullOrWhiteSpace(LastActivePackage))
                    writer.WriteString("last_active_package", LastActivePackage);

                if (!string.IsNullOrWhiteSpace(LastActivePackageVariant))
                    writer.WriteString("last_active_package_variant", LastActivePackageVariant);

                writer.WriteBoolean("tracking_ignore_all_logic", IgnoreAllLogic);
                writer.WriteBoolean("tracking_always_allow_clearing_locations", AlwaysAllowClearing);
                writer.WriteBoolean("tracking_display_all_locations", DisplayAllLocations);
                writer.WriteBoolean("tracking_auto_unpin_locations_on_clear", AutoUnpinLocationsOnClear);
                writer.WriteBoolean("tracking_pin_locations_on_item_capture", PinLocationsOnItemCapture);

                writer.WriteBoolean("assistance_fast_tool_tips", FastToolTips);
                writer.WriteBoolean("lua_support_53_version_checks", SupportLua53VersionChecks);
                writer.WriteBoolean("refresh_package_catalog_on_startup", RefreshPackageCatalogOnStartup);

                writer.WriteStartArray("package_repositories");
                foreach (string url in AdditionalRepositories)
                    writer.WriteStringValue(url);
                writer.WriteEndArray();

                if (mProviderSettings.Count > 0)
                {
                    writer.WriteStartObject("provider_settings");
                    foreach (var kvp in mProviderSettings)
                        writer.WriteString(kvp.Key, kvp.Value);
                    writer.WriteEndObject();
                }

                writer.WriteEndObject();
            }
            catch
            {
            }
        }
    }
}
