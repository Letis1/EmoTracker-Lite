using EmoTracker.Core;
using EmoTracker.Data.Media;
using System.Collections.Generic;
using System.ComponentModel;

namespace EmoTracker.Data.Items
{
    public class CompositeToggleItem : ItemBase
    {
        ToggleItem mItemA;
        ToggleItem mItemB;

        CodeProvider mProvidedCodes = new CodeProvider();
        Dictionary<KeyValuePair<bool, bool>, ImageReference> mIcons = new Dictionary<KeyValuePair<bool, bool>, ImageReference>();

        public CompositeToggleItem()
        {
        }

        public CompositeToggleItem(Sessions.TrackerState state)
        {
            OwnerState = state;
        }

        public class Stage : CodeProvider
        {
            public ImageReference Icon { get; set; }
        }

        public override bool CanProvideCode(string code)
        {
            if (mProvidedCodes.ProvidesCode(code))
                return true;

            return false;
        }

        public override IEnumerable<string> GetAllProvidedCodes() => mProvidedCodes.ProvidedCodes;

        public override uint ProvidesCode(string code)
        {
            if (mProvidedCodes.ProvidesCode(code))
                return 1;

            return 0;
        }
        public override void AdvanceToCode(string code = null)
        {
        }

        public override void OnLeftClick()
        {
            var itemA = mItemA;
            if (itemA != null)
                itemA.Active = !itemA.Active;
        }

        public override void OnRightClick()
        {
            var itemB = mItemB;
            if (itemB != null)
                itemB.Active = !itemB.Active;
        }

        protected void UpdateImage()
        {
            var itemA = mItemA;
            var itemB = mItemB;
            bool activeA = itemA != null ? itemA.Active : false;
            bool activeB = itemB != null ? itemB.Active : false;

            ImageReference icon = null;
            if (mIcons.TryGetValue(new KeyValuePair<bool, bool>(activeA, activeB), out icon))
            {
                Icon = icon;
            }
        }

        internal void InitializePack(
            string codes,
            ToggleItem itemA,
            ToggleItem itemB,
            IReadOnlyDictionary<KeyValuePair<bool, bool>, ImageReference> icons)
        {
            mProvidedCodes.AddCodes(codes);
            mItemA = itemA;
            mItemB = itemB;
            SubscribeSiblingChanges();

            foreach (var icon in icons)
                mIcons[icon.Key] = icon.Value;

            UpdateImage();
        }

        void SubscribeSiblingChanges()
        {
            var itemA = mItemA;
            var itemB = mItemB;
            if (itemA != null)
            {
                itemA.PropertyChanged -= MonitoredItem_PropertyChanged;
                itemA.PropertyChanged += MonitoredItem_PropertyChanged;
            }
            if (itemB != null)
            {
                itemB.PropertyChanged -= MonitoredItem_PropertyChanged;
                itemB.PropertyChanged += MonitoredItem_PropertyChanged;
            }
        }

        private void MonitoredItem_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            UpdateImage();
        }
    }
}
