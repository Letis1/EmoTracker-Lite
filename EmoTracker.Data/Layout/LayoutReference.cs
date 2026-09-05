using EmoTracker.Core;

namespace EmoTracker.Data.Layout
{
    public class LayoutReference : LayoutItem
    {
        private string _key;
        public string Key => _key;

        Layout mLayout;

        public Layout Layout
        {
            get { return mLayout; }
            set
            {
                if (ReferenceEquals(mLayout, value)) return;
                NotifyPropertyChanging();
                mLayout = value;
                NotifyPropertyChanged();
            }
        }

        internal void InitializePack(string key, Layout layout)
        {
            _key = key;
            mLayout = layout;
        }
    }
}
