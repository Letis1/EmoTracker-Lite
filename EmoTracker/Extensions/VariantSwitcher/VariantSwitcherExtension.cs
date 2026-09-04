using EmoTracker.Core;
using EmoTracker.Data.Sessions;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Extensions.VariantSwitcher
{
    public class VariantSwitcherExtension : ObservableObject, IExtension
    {
        public string Name => "Variant Switcher";
        public string UID => "emotracker_variant_switcher";
        public int Priority => -200;

        TrackerState mState;
        public TrackerState State => mState;

        public object StatusBarControl => new VariantSwitcherControl() { DataContext = this };

        public VariantSwitcherExtension() { }

        public void OnAttachedToState(TrackerState state)
        {
            mState = state;
        }

        public void OnDetachedFromState(TrackerState state)
        {
            mState = null;
        }
    }
}
