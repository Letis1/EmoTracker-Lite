using EmoTracker.Core;
using EmoTracker.Data;
using EmoTracker.Data.Notes;
using EmoTracker.Data.Sessions;
using Newtonsoft.Json.Linq;
using System.ComponentModel;

namespace EmoTracker.Extensions.NoteTaking
{
    public sealed class NoteTakingExtension : ObservableObject, IExtension
    {
        public string Name => "Note Taking";
        public string UID => "emotracker_note_taking";
        public int Priority => -300;

        TrackerState mState;
        public TrackerState State => mState;

        public NoteTakingSite Site { get; } = new NoteTakingSite();

        public NoteTakingExtension()
        {
            ((INotifyPropertyChanged)Site).PropertyChanged += OnSitePropertyChanged;
        }

        public object StatusBarControl => new NoteTakingStatusBarIndicator { DataContext = Site };

        public bool Empty => Site.Empty;

        public void OnAttachedToState(TrackerState state)
        {
            mState = state;
            Site.SetOwnerState(state);
        }

        public void OnDetachedFromState(TrackerState state)
        {
            Site.SetOwnerState(null);
            mState = null;
        }

        public JToken SerializeToJson()
        {
            return Site.AsJsonArray();
        }

        public bool DeserializeFromJson(JToken token)
        {
            if (token is JArray arr)
                return Site.PopulateWithJsonArray(arr);

            Site.Clear();
            return true;
        }

        void OnSitePropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(NoteTakingSite.Empty)
                || e.PropertyName == nameof(NoteTakingSite.Any))
            {
                NotifyPropertyChanged(nameof(Empty));
            }
        }
    }
}
