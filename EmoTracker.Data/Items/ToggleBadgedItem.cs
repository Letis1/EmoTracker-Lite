using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Media;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;

namespace EmoTracker.Data.Items
{
    [JsonTypeTags("toggle_badged")]
    public class ToggleBadgedItem : ItemBase
    {
        ImageReference mInactiveIcon;
        ImageReference mActiveIcon;
        CodeProvider mCodeProvider = new CodeProvider();

        ModelReference<ITrackableItem> mBaseItemRef;
        ITrackableItem mSubscribedBaseItem;

        public ToggleBadgedItem()
        {
            mBaseItemRef = new ModelReference<ITrackableItem>(this);
        }

        public ToggleBadgedItem(global::EmoTracker.Core.DataModel.ITrackerStateContext state)
        {
            mBaseItemRef = new ModelReference<ITrackableItem>(this);
            OwnerState = state;
        }

        public ITrackableItem BaseItem
        {
            get { return mBaseItemRef.Target; }
            set
            {
                var current = mBaseItemRef.Target;
                if (ReferenceEquals(current, value)) return;
                NotifyPropertyChanging();
                if (mSubscribedBaseItem != null)
                {
                    mSubscribedBaseItem.PropertyChanged -= BaseItem_PropertyChanged;
                    mSubscribedBaseItem = null;
                }
                mBaseItemRef.Set(value);
                if (value != null)
                {
                    value.PropertyChanged += BaseItem_PropertyChanged;
                    mSubscribedBaseItem = value;
                }
                NotifyPropertyChanged();
                UpdateDisplayIcon();
            }
        }

        public ImageReference ActiveIcon
        {
            get { return mActiveIcon; }
            set
            {
                mActiveIcon = value;
                UpdateDisplayIcon();
            }
        }

        private bool _active;
        public bool Active
        {
            get => _active;
            set
            {
                if (SetProperty(ref _active, value))
                    UpdateDisplayIcon();
            }
        }

        private void UpdateDisplayIcon()
        {
            var baseItem = BaseItem;
            if (baseItem != null)
            {
                PotentialIcon = LayeredImageReference.FromLayeredImageReferences(baseItem.PotentialIcon, mActiveIcon);
                Icon = LayeredImageReference.FromLayeredImageReferences(baseItem.Icon, Active ? mActiveIcon : mInactiveIcon);
            }
            else
            {
                PotentialIcon = mActiveIcon;
                Icon = Active ? mActiveIcon : mInactiveIcon;
            }
        }

        public override void OnLeftClick()
        {
            var baseItem = BaseItem;
            if (baseItem != null)
                baseItem.OnLeftClick();
        }

        public override void OnRightClick()
        {
            Active = !Active;
        }

        public override uint ProvidesCode(string code)
        {
            if (Active && CanProvideCode(code))
                return 1;

            return 0;
        }

        public override bool CanProvideCode(string code)
        {
            return mCodeProvider.ProvidesCode(code);
        }

        public override IEnumerable<string> GetAllProvidedCodes() => mCodeProvider.ProvidedCodes;

        public override void AdvanceToCode(string code = null)
        {
            Active = true;
        }

        public void AddProvidedCodes(string spec)
        {
            mCodeProvider.AddCodes(spec);
        }

        protected override void ParseDataInternal(JObject data, IGamePackage package)
        {
            var itemDb = (this.OwnerState as Sessions.TrackerState)?.Items;
            BaseItem = itemDb?.FindProvidingItemForCode(data.GetValue<string>("base_item"));

            string disabledImgMods = data.GetValue<string>("disabled_img_spec");
            disabledImgMods = data.GetValue<string>("disabled_img_mods", disabledImgMods);

            var pi = (this.OwnerState as Sessions.TrackerState)?.PackageInstance;
            mInactiveIcon = ImageReference.FromPackRelativePath(pi, data.GetValue<string>("disabled_img"), disabledImgMods ?? DisabledImageFilterSpec);
            ActiveIcon = ImageReference.FromPackRelativePath(pi, data.GetValue<string>("img"), data.GetValue<string>("img_mods"));

            Active = data.GetValue<bool>("initial_active_state", Active);
            AddProvidedCodes(data.GetValue<string>("codes"));
        }

        protected override bool Save(JObject data)
        {
            data["active"] = Active;
            return true;
        }

        protected override bool Load(JObject data)
        {
            Active = data.GetValue<bool>("active", Active);
            return true;
        }

        private void BaseItem_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            UpdateDisplayIcon();
        }
    }
}
