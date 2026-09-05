using EmoTracker.Core;

namespace EmoTracker.Extensions.NDI
{
    public class NDIExtension : ObservableObject
    {
        bool mbActive = false;
        public bool Active
        {
            get => mbActive;
            set => SetProperty(ref mbActive, value);
        }

        public NDIExtension() { }
    }
}
