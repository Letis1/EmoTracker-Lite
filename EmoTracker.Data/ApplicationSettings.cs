using EmoTracker.Core;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Sessions;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace EmoTracker.Data;

public class ApplicationSettings : ObservableSingleton<ApplicationSettings>
{
    readonly Dictionary<string, string> _providerSettings =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public string GetProviderSetting(string key, string defaultValue = null)
    {
        return _providerSettings.GetValueOrDefault(key, defaultValue);
    }

    public void SetProviderSetting(string key, string value)
    {
        if (value == null)
        {
            _providerSettings.Remove(key);
        }
        else
        {
            _providerSettings[key] = value;
        }

        WriteSettings();
    }

    internal void SeedIntoSession(SessionSettings target)
    {
        if (target == null) { return; }

        target.IgnoreAllLogic = IgnoreAllLogic;
        target.DisplayAllLocations = DisplayAllLocations;
        target.AlwaysAllowClearing = AlwaysAllowClearing;
        target.AutoUnpinLocationsOnClear = AutoUnpinLocationsOnClear;
        target.PinLocationsOnItemCapture = PinLocationsOnItemCapture;
    }

    // Defaults for new sessions. The UI asks the tracker to change the active session.
    public bool IgnoreAllLogic
    {
        get;
        set => SetProperty(ref field, value);
    } = SessionSettings.DefaultIgnoreAllLogic;

    public bool AutoUnpinLocationsOnClear
    {
        get;
        set => SetProperty(ref field, value);
    } = SessionSettings.DefaultAutoUnpinLocationsOnClear;

    public bool AlwaysAllowClearing
    {
        get;
        set => SetProperty(ref field, value);
    } = SessionSettings.DefaultAlwaysAllowClearing;

    public bool PinLocationsOnItemCapture
    {
        get;
        set => SetProperty(ref field, value);
    } = SessionSettings.DefaultPinLocationsOnItemCapture;

    public bool DisplayAllLocations
    {
        get;
        set => SetProperty(ref field, value);
    } = SessionSettings.DefaultDisplayAllLocations;

    public bool FastToolTips
    {
        get;
        set => SetProperty(ref field, value);
    } = false;

    public bool SupportLua53VersionChecks
    {
        get;
        set => SetProperty(ref field, value);
    } = true;

    public const int AutoTrackerMaxReconnectAttemptsDefault = 10;
    public int AutoTrackerMaxReconnectAttempts
    {
        get;
        set => SetProperty(ref field, Math.Max(0, value));
    } = AutoTrackerMaxReconnectAttemptsDefault;

    public bool RefreshPackageCatalogOnStartup
    {
        get;
        set => SetProperty(ref field, value);
    }

    readonly ObservableCollection<string> _packageRepositories = [];

    public double InitialX
    {
        get;
        set => SetProperty(ref field, value);
    } = double.NaN;

    public double InitialY
    {
        get;
        set => SetProperty(ref field, value);
    } = double.NaN;

    public double InitialWidth
    {
        get;
        set => SetProperty(ref field, value);
    } = -1.0;

    public double InitialHeight
    {
        get;
        set => SetProperty(ref field, value);
    } = -1.0;

    public bool InitialMaximized
    {
        get;
        set => SetProperty(ref field, value);
    } = false;

    public bool AlwaysOnTop
    {
        get;
        set => SetProperty(ref field, value);
    } = false;

    public bool PromptOnRefreshClose
    {
        get;
        set => SetProperty(ref field, value);
    } = false;

    public string ServiceBaseUrl
    {
        get;
        set => SetProperty(ref field, value);
    } = "https://emotracker-community.github.io/EmoTracker-Service/service/";

    public string LastActivePackage
    {
        get;
        set => SetProperty(ref field, value);
    }

    public string LastActivePackageVariant
    {
        get;
        set => SetProperty(ref field, value);
    }

    public string CommandLinePackage
    {
        get;
        set => SetProperty(ref field, value);
    }

    public string CommandLinePackageVariant
    {
        get;
        set => SetProperty(ref field, value);
    }

    public bool NoAsyncImages
    {
        get;
        set => SetProperty(ref field, value);
    }

    public double NdiFrameRate
    {
        get;
        set => SetProperty(ref field, Math.Max(value, 1.0));
    } = 30.0;

    public int NdiOutputScale
    {
        get;
        set => SetProperty(ref field, Math.Max(value, 1));
    } = 1;

    public IEnumerable<string> AdditionalRepositories => _packageRepositories;

    public ApplicationSettings()
    {
        LoadSettings();

        PropertyChanged += LocalPropertyChanged;
        _packageRepositories.CollectionChanged += RepositoriesModified;
    }

    void RepositoriesModified(object sender, NotifyCollectionChangedEventArgs e)
    {
    }

    void LocalPropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        WriteSettings();
    }

    string SettingsPath => Path.Combine(UserDirectory.Path, "application_settings.json");

    void LoadSettings()
    {
        try
        {
            var path = SettingsPath;
            if (File.Exists(path))
            {
                var root = JsonValues.ParseObject(File.ReadAllText(path));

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
                ServiceBaseUrl = root.StringProperty("service_base_url", ServiceBaseUrl);

                IgnoreAllLogic = root.BoolProperty("tracking_ignore_all_logic", false);
                AlwaysAllowClearing = root.BoolProperty("tracking_always_allow_clearing_locations", false);
                DisplayAllLocations = root.BoolProperty("tracking_display_all_locations", false);
                AutoUnpinLocationsOnClear = root.BoolProperty("tracking_auto_unpin_locations_on_clear", true);
                PinLocationsOnItemCapture = root.BoolProperty("tracking_pin_locations_on_item_capture", true);
                AutoTrackerMaxReconnectAttempts = root.IntProperty(
                    "auto_tracking_max_reconnect_attempts", AutoTrackerMaxReconnectAttemptsDefault);

                FastToolTips = root.BoolProperty("assistance_fast_tool_tips", false);
                SupportLua53VersionChecks = root.BoolProperty("lua_support_53_version_checks", true);
                RefreshPackageCatalogOnStartup = root.BoolProperty(
                    "refresh_package_catalog_on_startup",
                    fallback: false
                );

                if (root.ArrayProperty("package_repositories") is { } repositories)
                {
                    foreach (var entry in repositories.EnumerateArray())
                    {
                        var url = entry.ValueKind == JsonValueKind.String ? entry.GetString() : null;
                        if (!string.IsNullOrWhiteSpace(url)
                            && !_packageRepositories.Contains(url, StringComparer.OrdinalIgnoreCase))
                        {
                            _packageRepositories.Add(url);
                        }
                    }
                }

                if (root.ObjectProperty("provider_settings") is { } providerSettings)
                {
                    foreach (var setting in providerSettings.EnumerateObject())
                    {
                        if (setting.Value.ValueKind == JsonValueKind.String)
                        {
                            _providerSettings[setting.Name] = setting.Value.GetString();
                        }
                    }
                }
            }

            var cargs = Environment.GetCommandLineArgs();
            for (var n = 0; n < cargs.Length; n++)
            {
                if (String.Equals(cargs[n], "--pack"))
                {
                    n++;
                    if (n > cargs.Length - 1) { break; }

                    CommandLinePackage = cargs[n];
                }

                if (String.Equals(cargs[n], "--variant"))
                {
                    n++;
                    if (n > cargs.Length - 1) { break; }

                    CommandLinePackageVariant = cargs[n];
                }

                if (String.Equals(cargs[n], "--no-async-images"))
                {
                    NoAsyncImages = true;
                }
            }
        }
        catch { }
    }

    void WriteSettings()
    {
        try
        {
            using var stream = File.Open(SettingsPath, FileMode.Create);
            using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });

            writer.WriteStartObject();

            if (!double.IsNaN(InitialX))
            {
                writer.WriteNumber("initial_x", InitialX);
            }

            if (!double.IsNaN(InitialY))
            {
                writer.WriteNumber("initial_y", InitialY);
            }

            if (InitialWidth >= 0.0)
            {
                writer.WriteNumber("initial_width", InitialWidth);
            }

            if (InitialHeight >= 0.0)
            {
                writer.WriteNumber("initial_height", InitialHeight);
            }

            writer.WriteBoolean("initial_maximized", InitialMaximized);

            if (NdiFrameRate > 1.0)
            {
                writer.WriteNumber("ndi_frame_rate", NdiFrameRate);
            }

            if (NdiOutputScale > 1)
            {
                writer.WriteNumber("ndi_output_scale", NdiOutputScale);
            }

            writer.WriteBoolean("always_on_top", AlwaysOnTop);
            writer.WriteBoolean("prompt_on_refresh_close", PromptOnRefreshClose);

            if (!string.IsNullOrWhiteSpace(ServiceBaseUrl))
            {
                writer.WriteString("service_base_url", ServiceBaseUrl);
            }

            if (!string.IsNullOrWhiteSpace(LastActivePackage))
            {
                writer.WriteString("last_active_package", LastActivePackage);
            }

            if (!string.IsNullOrWhiteSpace(LastActivePackageVariant))
            {
                writer.WriteString("last_active_package_variant", LastActivePackageVariant);
            }

            writer.WriteBoolean("tracking_ignore_all_logic", IgnoreAllLogic);
            writer.WriteBoolean("tracking_always_allow_clearing_locations", AlwaysAllowClearing);
            writer.WriteBoolean("tracking_display_all_locations", DisplayAllLocations);
            writer.WriteBoolean("tracking_auto_unpin_locations_on_clear", AutoUnpinLocationsOnClear);
            writer.WriteBoolean("tracking_pin_locations_on_item_capture", PinLocationsOnItemCapture);
            writer.WriteNumber("auto_tracking_max_reconnect_attempts", AutoTrackerMaxReconnectAttempts);

            writer.WriteBoolean("assistance_fast_tool_tips", FastToolTips);
            writer.WriteBoolean("lua_support_53_version_checks", SupportLua53VersionChecks);
            writer.WriteBoolean("refresh_package_catalog_on_startup", RefreshPackageCatalogOnStartup);

            writer.WriteStartArray("package_repositories");
            foreach (var url in AdditionalRepositories)
            {
                writer.WriteStringValue(url);
            }

            writer.WriteEndArray();

            if (_providerSettings.Count > 0)
            {
                writer.WriteStartObject("provider_settings");
                foreach (var kvp in _providerSettings)
                {
                    writer.WriteString(kvp.Key, kvp.Value);
                }

                writer.WriteEndObject();
            }

            writer.WriteEndObject();
        }
        catch { }
    }
}
