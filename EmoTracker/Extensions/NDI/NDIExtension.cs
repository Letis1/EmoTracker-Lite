using EmoTracker.Core;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Extensions.NDI
{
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
                    NotifyPropertyChanged(nameof(StatusBarControl));
                }
            }
        }

        public object StatusBarControl
            => mbActive ? new NDIStatusIndicator { DataContext = this } : null;

        public NDIExtension() { }
    }
}
