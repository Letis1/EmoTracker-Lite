using EmoTracker.Core;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Layout;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Settings;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.IO;

namespace EmoTracker.Data.Sessions
{
    public static class PackageLoader
    {
        public sealed class PackageLoadEventArgs : EventArgs
        {
            public TrackerState Target { get; }
            public IGamePackage Package { get; }
            public IGamePackageVariant Variant { get; }
            public bool IsCandidateActivation { get; }

            public PackageLoadEventArgs(
                TrackerState target,
                IGamePackage package,
                IGamePackageVariant variant,
                bool isCandidateActivation = false)
            {
                Target = target;
                Package = package;
                Variant = variant;
                IsCandidateActivation = isCandidateActivation;
            }
        }

        public static event EventHandler<PackageLoadEventArgs> OnPackageLoadStarting;

        public static event EventHandler<PackageLoadEventArgs> OnPackageLoadComplete;

        [ThreadStatic]
        static bool mInProgress;

        internal static bool IsLoading => mInProgress;

        public static void LoadInto(
            TrackerState target,
            IGamePackage package,
            IGamePackageVariant variant,
            bool suspendPackReadyEvent = false)
            => LoadIntoCore(target, package, variant, suspendPackReadyEvent, null, true, true);

        internal static void LoadCandidateInto(
            TrackerState target,
            IGamePackage package,
            IGamePackageVariant variant,
            IProgress<string> progress,
            bool suspendPackReadyEvent = false)
            => LoadIntoCore(target, package, variant, suspendPackReadyEvent, progress, false, false);

        internal static void RaiseCandidateLoadStarting(
            TrackerState target,
            IGamePackage package,
            IGamePackageVariant variant)
            => OnPackageLoadStarting?.Invoke(
                null,
                new PackageLoadEventArgs(target, package, variant, isCandidateActivation: true));

        internal static void RaiseCandidateLoadComplete(
            TrackerState target,
            IGamePackage package,
            IGamePackageVariant variant)
            => LoadPhaseTiming.Fanout(
                "CandidateLoadComplete",
                OnPackageLoadComplete,
                null,
                new PackageLoadEventArgs(target, package, variant, isCandidateActivation: true));

        static void LoadIntoCore(
            TrackerState target,
            IGamePackage package,
            IGamePackageVariant variant,
            bool suspendPackReadyEvent,
            IProgress<string> progress,
            bool raiseLifecycleEvents,
            bool reloadApplicationColors)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));

            if (mInProgress)
                return;
            mInProgress = true;

            var evtArgs = new PackageLoadEventArgs(target, package, variant);

            try
            {
                progress?.Report("Preparing tracker…");
                LoadPhaseTiming.NoteMemory("before pack load");
                target.Locations.PushSuspendRefresh();

                target.Locations.RuleCache.Clear();

                if (raiseLifecycleEvents)
                    OnPackageLoadStarting?.Invoke(null, evtArgs);

                ResetPackageSettings(target);

                target.Layouts.Clear();
                target.Maps.Reset();
                target.Locations.Reset();
                target.Items.Reset();
                target.Scripts.Reset();

                FlushImageCaches(target.PackageInstance);

                if (reloadApplicationColors)
                    ApplicationColors.Instance.LoadColors();

                if (package != null)
                {
                    target.Scripts.Output("Beginning Package Load");
                    using (new LoggingBlock(target.Scripts))
                    {
                        target.Scripts.Output(string.Format("Package: {0}", package.UniqueID));
                        if (variant != null)
                            target.Scripts.Output(string.Format("Variant: {0}", variant.UniqueID));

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

                mInProgress = false;

                if (raiseLifecycleEvents)
                    OnPackageLoadComplete?.Invoke(null, evtArgs);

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
            if (pi == null) return;
            lock (pi.SourceImageCacheLock)
            {
                foreach (var kvp in pi.SourceImageCache)
                    (kvp.Value as IDisposable)?.Dispose();
                pi.SourceImageCache.Clear();
            }
            foreach (var kvp in pi.ImageCache)
                (kvp.Value as IDisposable)?.Dispose();
            pi.ImageCache.Clear();
        }

        static void ResetPackageSettings(TrackerState target)
        {
            target.AllowResize = true;
            target.DisabledImageFilterSpec = TrackerDefaults.DisabledImageFilterSpec;
        }

        static void LoadPackageSettings(TrackerState target, IGamePackage package)
        {
            if (package == null) return;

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
                            using (StreamReader reader = new StreamReader(s))
                            {
                                JObject root = (JObject)JToken.ReadFrom(new JsonTextReader(reader));
                                target.AllowResize = root.GetValue<bool>("allow_resize", true);

                                string spec = root.GetValue<string>("disabled_image_filter", null);
                                if (spec != null)
                                    target.DisabledImageFilterSpec = spec;

                                target.Locations.ParseLocationVisualProperties(root, target.Locations.Root, package);

                                AccessibilityRule.EnableCache = root.GetValue<bool>("enable_accessibility_rule_caching", true);

                                bLoadedSettings = true;
                            }
                        }
                        catch (Exception e)
                        {
                            target.Scripts.OutputException(e);
                        }
                    }
                }
            }

            if (!bLoadedSettings)
            {
                target.Scripts.OutputWarning("Loading legacy package settings from tracker_layout.json");
                using (new LoggingBlock(target.Scripts))
                {
                    try
                    {
                        using (Stream s = package.Open("tracker_layout.json", target.PackageInstance?.ActiveVariant))
                        {
                            if (s == null) return;
                            using (StreamReader reader = new StreamReader(s))
                            {
                                JObject root = (JObject)JToken.ReadFrom(new JsonTextReader(reader));
                                target.AllowResize = root.GetValue<bool>("allow_resize", true);
                                string spec = root.GetValue<string>("disabled_image_filter", null);
                                if (spec != null)
                                    target.DisabledImageFilterSpec = spec;

                                target.Locations.ParseLocationVisualProperties(root, target.Locations.Root, package);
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
    }

    static class TrackerDefaults
    {
        public const string DisabledImageFilterSpec = "grayscale, dim";
    }
}
