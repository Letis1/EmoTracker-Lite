using EmoTracker.Data.Packages;
using EmoTracker.Data.Packages.Schema;
using System;
using System.IO;

namespace EmoTracker.Data.Sessions;

public static class PackageLoader
{
    [field: ThreadStatic] internal static bool IsLoading { get; private set; }

    internal static void LoadCandidateInto(
        TrackerState target,
        GamePack package,
        PackVariant variant,
        IProgress<string> progress,
        bool suspendPackReadyEvent = false)
    {
        LoadIntoCore(target, package, variant, suspendPackReadyEvent, progress);
    }

    static void LoadIntoCore(
        TrackerState target,
        GamePack package,
        PackVariant variant,
        bool suspendPackReadyEvent,
        IProgress<string> progress)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (IsLoading) { return; }

        IsLoading = true;

        try
        {
            progress?.Report("Preparing tracker…");
            LoadPhaseTiming.NoteMemory("before pack load");
            package?.RefreshFiles();
            target.Locations.PushSuspendRefresh();
            target.Locations.Reset();

            if (package == null) { return; }

            target.Scripts.Output("Beginning Package Load");
            using (new LoggingBlock(target.Scripts))
            {
                target.Scripts.Output($"Package: {package.UniqueId}");
                if (variant != null)
                {
                    target.Scripts.Output($"Variant: {variant.UniqueId}");
                }

                progress?.Report("Loading settings…");
                LoadPhaseTiming.Time("load: settings", () => LoadPackageSettings(target, package));

                progress?.Report("Running pack scripts…");
                LoadPhaseTiming.Time("load: scripts", () => target.Scripts.Load(package));

                LoadPhaseTiming.NoteMemory("after scripts");
                progress?.Report("Loading items…");
                LoadPhaseTiming.Time("load: items", () => target.Items.LegacyLoad(package, target));
                progress?.Report("Loading maps…");
                LoadPhaseTiming.Time("load: maps", () => target.Maps.LegacyLoad(package, target));
                progress?.Report("Loading locations…");
                LoadPhaseTiming.Time("load: locations", () => target.Locations.LegacyLoad(package, target));
            }

            target.Scripts.Output("Package Load Finished");
        }
        finally
        {
            progress?.Report("Finalizing tracker…");
            LoadPhaseTiming.NoteMemory("after pack load");
            try { target.Locations.RuleCache.Clear(); }
            catch (Exception e) { target.Scripts?.OutputException(e); }

            try { target.Items.BuildCodeIndex(); }
            catch (Exception e) { target.Scripts?.OutputException(e); }

            target.Locations.PopSuspendRefresh();

            IsLoading = false;

            if (!suspendPackReadyEvent)
            {
                target.Scripts?.InvokeStandardCallback(StandardCallback.PackReady);

                try
                {
                    target.Locations.RefreshAccessibility();
                }
                catch (Exception e)
                {
                    target.Scripts?.OutputException(e);
                }
            }
        }
    }

    static void Apply(TrackerState target, PackageSettingsDto settings)
    {
        target.AllowResize = settings.AllowResize ?? true;
        target.DefaultItemCaptureLayout = string.IsNullOrWhiteSpace(settings.CaptureItemLayoutDefault)
            ? TrackerState.StandardItemCaptureLayout
            : settings.CaptureItemLayoutDefault;

        if (settings.DisabledImageFilter != null)
        {
            target.DisabledImageFilterSpec = settings.DisabledImageFilter;
        }

        target.Locations.ApplyPackageVisualProperties(settings, target.Locations.Root);
    }

    static void LoadPackageSettings(TrackerState target, GamePack package)
    {
        if (package == null) { return; }
        target.DefaultItemCaptureLayout = TrackerState.StandardItemCaptureLayout;

        var loadedSettings = false;
        using (var s = package.Open("settings.json", target.PackageInstance?.ActiveVariant))
        {
            if (s != null)
            {
                target.Scripts.Output("Loading package settings");
                using (new LoggingBlock(target.Scripts))
                {
                    try
                    {
                        using var reader = new StreamReader(s);
                        var settings = PackageSchema.ParsePackageSettings(reader.ReadToEnd());
                        if (settings != null)
                        {
                            Apply(target, settings);
                            target.Locations.RuleCache.Enabled = settings.EnableAccessibilityRuleCaching ?? true;
                        }

                        loadedSettings = true;
                    }
                    catch (Exception e)
                    {
                        target.Scripts.OutputException(e);
                    }
                }
            }
        }

        if (loadedSettings) { return; }

        target.Scripts.OutputWarning("Loading legacy package settings from tracker_layout.json");
        using (new LoggingBlock(target.Scripts))
        {
            try
            {
                using (var s = package.Open("tracker_layout.json", target.PackageInstance?.ActiveVariant))
                {
                    if (s == null) { return; }

                    using var reader = new StreamReader(s);
                    var settings = PackageSchema.ParsePackageSettings(reader.ReadToEnd());
                    if (settings != null)
                    {
                        Apply(target, settings);
                    }
                }
            }
            catch (Exception e)
            {
                target.Scripts.OutputException(e);
            }
        }
    }
}
