using EmoTracker.Core;
using EmoTracker.Core.DataModel;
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

            public PackageLoadEventArgs(TrackerState target, IGamePackage package, IGamePackageVariant variant)
            {
                Target = target;
                Package = package;
                Variant = variant;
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
        {
            if (target == null) throw new ArgumentNullException(nameof(target));

            if (mInProgress)
                return;
            mInProgress = true;

            var evtArgs = new PackageLoadEventArgs(target, package, variant);

            try
            {
                target.Locations.PushSuspendRefresh();

                target.Locations.RuleCache.Clear();

                OnPackageLoadStarting?.Invoke(null, evtArgs);

                ResetPackageSettings(target);

                target.Layouts.Clear();
                target.Maps.Reset();
                target.Locations.Reset();
                target.Items.Reset();
                target.Scripts.Reset();

                FlushImageCaches(target.PackageInstance);

                ApplicationColors.Instance.LoadColors();

                if (package != null)
                {
                    target.Scripts.Output("Beginning Package Load");
                    using (new LoggingBlock(target.Scripts))
                    {
                        target.Scripts.Output(string.Format("Package: {0}", package.UniqueID));
                        if (variant != null)
                            target.Scripts.Output(string.Format("Variant: {0}", variant.UniqueID));

                        LoadPackageSettings(target, package);

                        target.Scripts.Load(package);

                        target.Items.LegacyLoad(package, target);
                        target.Maps.LegacyLoad(package, target);
                        target.Locations.LegacyLoad(package, target);
                    }
                    target.Scripts.Output("Package Load Finished");
                }
            }
            finally
            {
                try { target.Locations.RuleCache.Clear(); }
                catch (Exception e) { target.Scripts?.OutputException(e); }

                try { target.Items.BuildCodeIndex(); }
                catch (Exception e) { target.Scripts?.OutputException(e); }

                target.Locations.PopSuspendRefresh();

                mInProgress = false;

                OnPackageLoadComplete?.Invoke(null, evtArgs);

                if (!suspendPackReadyEvent)
                {
                    ((IScriptManager)target.Scripts)?.InvokeStandardCallback(StandardCallback.PackReady);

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
