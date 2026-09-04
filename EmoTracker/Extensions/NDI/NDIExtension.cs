using EmoTracker.Core;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Extensions.NDI
{
    /// <summary>
    /// NDI broadcast of the active tab's content.
    ///
    /// <para>
    /// The broadcast surfaces (visible <see cref="UI.BroadcastView"/>
    /// and off-screen <see cref="HiddenBroadcastWindow"/>) are owned by
    /// MainWindow and flip <see cref="Active"/> here as they start and
    /// stop.
    /// </para>
    /// </summary>
    public class NDIExtension : ObservableObject, IExtension
    {
        public string Name => "NewTek NDI®";
        public string UID  => "newtek_ndi_support";
        public int    Priority => -20000;

        bool mbActive = false;
        public bool Active
        {
            get => mbActive;
            set
            {
                if (SetProperty(ref mbActive, value))
                {
                    // Active toggles whether StatusBarControl returns a
                    // control or null — fire PropertyChanged so the
                    // status-bar binding re-fetches.
                    NotifyPropertyChanged(nameof(StatusBarControl));
                }
            }
        }

        // Return a control only when NDI is actively broadcasting. When
        // inactive, return null so the status-bar ItemsControl skips this
        // slot entirely (otherwise the wrapper ContentControl still
        // consumes WrapPanel width even when the inner image is
        // collapsed).
        public object StatusBarControl
            => mbActive ? new NDIStatusIndicator { DataContext = this } : null;

        public NDIExtension() { }
    }
}
