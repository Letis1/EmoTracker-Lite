using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Media;
using EmoTracker.Data.Sessions;
using Newtonsoft.Json.Linq;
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

        public CompositeToggleItem(ITrackerStateContext state)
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

        protected override void ParseDataInternal(JObject data, IGamePackage package)
        {
            Capturable = false;

            mProvidedCodes.AddCodes(data.GetValue<string>("codes"));

            var itemDb = (this.OwnerState as TrackerState)?.Items;
            mItemA = itemDb?.FindProvidingItemForCode(data.GetValue<string>("item_left")) as ToggleItem;
            mItemB = itemDb?.FindProvidingItemForCode(data.GetValue<string>("item_right")) as ToggleItem;

            SubscribeSiblingChanges();

            JArray imageMap = (JArray)data.GetValue("images");
            foreach (JObject imageData in imageMap)
            {
                string imgName = imageData.GetValue<string>("img");
                var img = ImageReference.FromPackRelativePath((this.OwnerState as TrackerState)?.PackageInstance, imgName, imageData.GetValue<string>("img_mods"));

                if (img != null)
                {
                    bool bLeftState = imageData.GetValue<bool>("left");
                    bool bRightState = imageData.GetValue<bool>("right");

                    mIcons[new KeyValuePair<bool, bool>(bLeftState, bRightState)] = img;
                }
            }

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
