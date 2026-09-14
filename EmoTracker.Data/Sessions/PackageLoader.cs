using EmoTracker.Data.Locations;
using EmoTracker.Data.Media;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Packages.Schema;
using EmoTracker.Data.Settings;
using System;
using System.Collections.Generic;
using System.IO;

namespace EmoTracker.Data.Sessions;

public static class PackageLoader
{
    [field: ThreadStatic]
    internal static bool IsLoading { get; private set; }

    public static event EventHandler<PackageLoadEventArgs> OnPackageLoadStarting;

    public static event EventHandler<PackageLoadEventArgs> OnPackageLoadComplete;

    public static void LoadInto(
        TrackerState target,
        GamePack package,
        PackVariant variant,
        bool suspendPackReadyEvent = false)
    {
        LoadIntoCore(
            target,
            package,
            variant,
            suspendPackReadyEvent,
            progress: null,
            raiseLifecycleEvents: true,
            reloadApplicationColors: true
        );
    }

    internal static void LoadCandidateInto(
        TrackerState target,
        GamePack package,
        PackVariant variant,
        IProgress<string> progress,
        bool suspendPackReadyEvent = false)
    {
        LoadIntoCore(
            target,
            package,
            variant,
            suspendPackReadyEvent,
            progress,
            raiseLifecycleEvents: false,
            reloadApplicationColors: false
        );
    }

    internal static void RaiseCandidateLoadStarting(TrackerState target, GamePack package, PackVariant variant) =>
        OnPackageLoadStarting?.Invoke(
            sender: null,
            new PackageLoadEventArgs(target, package, variant, isCandidateActivation: true)
        );

    internal static void RaiseCandidateLoadComplete(TrackerState target, GamePack package, PackVariant variant) =>
        LoadPhaseTiming.Fanout(
            "CandidateLoadComplete",
            OnPackageLoadComplete,
            sender: null,
            new PackageLoadEventArgs(target, package, variant, isCandidateActivation: true)
        );

    static void LoadIntoCore(
        TrackerState target,
        GamePack package,
        PackVariant variant,
        bool suspendPackReadyEvent,
        IProgress<string> progress,
        bool raiseLifecycleEvents,
        bool reloadApplicationColors)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (IsLoading) { return; }

        IsLoading = true;

        var evtArgs = new PackageLoadEventArgs(target, package, variant);

        try
        {
            progress?.Report("Preparing tracker…");
            LoadPhaseTiming.NoteMemory("before pack load");
            package?.RefreshFiles();
            target.Locations.PushSuspendRefresh();

            target.Locations.RuleCache.Clear();

            if (raiseLifecycleEvents)
            {
                OnPackageLoadStarting?.Invoke(sender: null, evtArgs);
            }

            ResetPackageSettings(target);

            target.Layouts.Clear();
            target.Maps.Reset();
            target.Locations.Reset();
            target.Items.Reset();
            target.Scripts.Reset();

            FlushImageCaches(target.PackageInstance);

            if (reloadApplicationColors)
            {
                ApplicationColors.Instance.LoadColors();
            }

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

            if (raiseLifecycleEvents)
            {
                OnPackageLoadComplete?.Invoke(sender: null, evtArgs);
            }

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

    static void FlushImageCaches(PackageInstance pi)
    {
        if (pi == null) { return; }
        lock (pi.SourceImageCacheLock)
        {
            foreach (KeyValuePair<string, object> kvp in pi.SourceImageCache)
            {
                (kvp.Value as IDisposable)?.Dispose();
            }
            pi.SourceImageCache.Clear();
        }
        foreach (KeyValuePair<ImageReference, object> kvp in pi.ImageCache)
        {
            (kvp.Value as IDisposable)?.Dispose();
        }
        pi.ImageCache.Clear();
    }

    static void Apply(TrackerState target, PackageSettingsDto settings)
    {
        target.AllowResize = settings.AllowResize ?? true;

        if (settings.DisabledImageFilter != null)
        {
            target.DisabledImageFilterSpec = settings.DisabledImageFilter;
        }

        target.Locations.ApplyPackageVisualProperties(settings, target.Locations.Root);
    }

    static void ResetPackageSettings(TrackerState target)
    {
        target.AllowResize = true;
        target.DisabledImageFilterSpec = TrackerDefaults.DisabledImageFilterSpec;
    }

    static void LoadPackageSettings(TrackerState target, GamePack package)
    {
        if (package == null) { return; }

        bool bLoadedSettings = false;
        using (Stream s = package.Open("settings.json", target.PackageInstance?.ActiveVariant))
        {
            if (s != null)
            {
                target.Scripts.Output("Loading package settings");
                using (new LoggingBlock(target.Scripts))
                {
                    try
                    {
                        using var reader = new StreamReader(s);
                        PackageSettingsDto settings = PackageSchema.ParsePackageSettings(reader.ReadToEnd());
                        if (settings != null)
                        {
                            Apply(target, settings);
                            AccessibilityRule.EnableCache = settings.EnableAccessibilityRuleCaching ?? true;
                        }

                        bLoadedSettings = true;
                    }
                    catch (Exception e)
                    {
                        target.Scripts.OutputException(e);
                    }
                }
            }
        }

        if (bLoadedSettings) { return; }
        target.Scripts.OutputWarning("Loading legacy package settings from tracker_layout.json");
        using (new LoggingBlock(target.Scripts))
        {
            try
            {
                using (Stream s = package.Open("tracker_layout.json", target.PackageInstance?.ActiveVariant))
                {
                    if (s == null) { return; }
                    using var reader = new StreamReader(s);
                    PackageSettingsDto settings = PackageSchema.ParsePackageSettings(reader.ReadToEnd());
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

    public sealed class PackageLoadEventArgs : EventArgs
    {
        public PackageLoadEventArgs(
            TrackerState target,
            GamePack package,
            PackVariant variant,
            bool isCandidateActivation = false)
        {
            Target = target;
            Package = package;
            Variant = variant;
            IsCandidateActivation = isCandidateActivation;
        }
        public TrackerState Target { get; }
        public GamePack Package { get; }
        public PackVariant Variant { get; }
        public bool IsCandidateActivation { get; }
    }
}

internal static class TrackerDefaults
{
    public const string DisabledImageFilterSpec = "grayscale, dim";
}
