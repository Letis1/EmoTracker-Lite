using EmoTracker.Core;
using EmoTracker.Data.Sessions;
using System;

namespace EmoTracker
{
    public class WindowContext : ObservableObject
    {
        readonly Guid mId = Guid.NewGuid();
        public Guid Id => mId;

        static int sNextSeq = 0;
        readonly int mSeq = System.Threading.Interlocked.Increment(ref sNextSeq);
        public int Sequence => mSeq;

        string mName;
        public string Name
        {
            get => mName;
            set => SetProperty(ref mName, value);
        }

        TrackerState mActiveState;
        public TrackerState ActiveState
        {
            get => mActiveState;
            set
            {
                if (SetProperty(ref mActiveState, value))
                {
                    NotifyPropertyChanged(nameof(ActivePackageInstance));
                    NotifyPropertyChanged(nameof(ActiveGamePackage));
                    NotifyPropertyChanged(nameof(WindowTitle));
                    NotifyPropertyChanged(nameof(HasActiveState));
                    NotifyPropertyChanged(nameof(BroadcastLayout));
                    NotifyPropertyChanged(nameof(ActiveExtensions));
                }
            }
        }

        public EmoTracker.Data.Layout.Layout BroadcastLayout
            => mActiveState?.Layouts?.FindLayout("tracker_broadcast");

        public void RefreshBroadcastLayout()
            => NotifyPropertyChanged(nameof(BroadcastLayout));

        /// <summary>
        /// This window broadcasts its active tab as its own NDI source, so
        /// the service is per-window rather than shared.
        /// </summary>
        public EmoTracker.Extensions.NDI.NDIExtension Ndi { get; }
            = new EmoTracker.Extensions.NDI.NDIExtension();

        /// <summary>
        /// Everything the status bar can show, in display order:
        /// application services, this window, then the active tab.
        /// </summary>
        public System.Collections.Generic.IReadOnlyList<EmoTracker.Extensions.IExtension> ActiveExtensions
        {
            get
            {
                var app = ApplicationModel.Instance;
                var result = new System.Collections.Generic.List<EmoTracker.Extensions.IExtension>
                {
                    app.VoiceControl,
                    app.LuaDebugger,
                    app.TwitchChat,
                    Ndi,
                };

                var services = app.ServicesFor(mActiveState);
                if (services != null)
                    result.AddRange(services.All);

                return result;
            }
        }

        public PackageInstance ActivePackageInstance
        {
            get
            {
                var state = mActiveState;
                if (state == null) return null;
                foreach (var pi in EmoTracker.ApplicationModel.Instance.PackageInstances)
                {
                    if (pi.States.ContainsKey(state.Id))
                        return pi;
                }
                return null;
            }
        }

        public EmoTracker.Data.IGamePackage ActiveGamePackage
            => mActiveState?.PackageInstance?.GamePackage;

        public bool HasActiveState => mActiveState != null;

        public string WindowTitle
        {
            get
            {
                var pi = mActiveState?.PackageInstance;
                var pkg = pi?.GamePackage;
                if (pkg == null)
                    return string.Format("EmoTracker {0}", EmoTracker.Core.ApplicationVersion.Current);

                var variant = pi.ActiveVariant;
                if (variant != null)
                    return string.Format("EmoTracker {0}  ::  {1} | {2}",
                        EmoTracker.Core.ApplicationVersion.Current,
                        pkg.DisplayName, variant.DisplayName);
                return string.Format("EmoTracker {0}  ::  {1}",
                    EmoTracker.Core.ApplicationVersion.Current,
                    pkg.DisplayName);
            }
        }

        public object OwnerWindow { get; internal set; }

        public WindowContext(string name = null)
        {
            mName = name;
        }
    }
}
