using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Media;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System.Linq;

namespace EmoTracker.Data.Items
{
    public abstract class ItemBase : ModelTypeBase, ITrackableItem
    {
        private string _name;
        public string Name
        {
            get => _name;
            set => SetProperty(ref _name, value);
        }

        private string _badgeText;
        public string BadgeText
        {
            get => _badgeText;
            set => SetProperty(ref _badgeText, value);
        }

        private string _badgeTextColor = "WhiteSmoke";
        public string BadgeTextColor
        {
            get => _badgeTextColor;
            set => SetProperty(ref _badgeTextColor, value);
        }

        private bool _capturable = true;
        public bool Capturable
        {
            get => _capturable;
            set => SetProperty(ref _capturable, value);
        }

        private bool _maskInput;
        public bool MaskInput
        {
            get => _maskInput;
            set => SetProperty(ref _maskInput, value);
        }

        private bool _ignoreUserInput;
        public bool IgnoreUserInput
        {
            get => _ignoreUserInput;
            set => SetProperty(ref _ignoreUserInput, value);
        }

        private string[] _phoneticSubstitutes;
        public string[] PhoneticSubstitutes
        {
            get => _phoneticSubstitutes;
            set => SetProperty(ref _phoneticSubstitutes, value);
        }

        private ImageReference _icon;
        public ImageReference Icon
        {
            get => _icon;
            set
            {
                if (SetProperty(ref _icon, value))
                {
                    NotifyPropertyChanged("PotentialIcon");
                    InvalidateAccessibility();
                }
            }
        }

        private string _disabledImageFilterSpec;
        public string DisabledImageFilterSpec
        {
            get
            {
                if (_disabledImageFilterSpec != null) return _disabledImageFilterSpec;
                return (this.OwnerState as Sessions.TrackerState)?.DisabledImageFilterSpec
                    ?? Sessions.ActiveSession.Primary?.DisabledImageFilterSpec
                    ?? "grayscale, dim";
            }
            set
            {
                if (!EqualityComparer<string>.Default.Equals(_disabledImageFilterSpec, value))
                {
                    NotifyPropertyChanging();
                    _disabledImageFilterSpec = value;
                    NotifyPropertyChanged();
                }
            }
        }

        private ImageReference _potentialIcon;
        public ImageReference PotentialIcon
        {
            get => _potentialIcon ?? _icon;
            set
            {
                _potentialIcon = value;
                NotifyPropertyChanged();
            }
        }

        public void InvalidateAccessibility()
        {
            var locDb = (this.OwnerState as Sessions.TrackerState)?.Locations;
            locDb?.RefreshAccessibility();
        }

        public abstract void OnLeftClick();
        public abstract void OnRightClick();

        public abstract uint ProvidesCode(string code);
        public abstract bool CanProvideCode(string code);
        public abstract void AdvanceToCode(string code = null);

        public virtual IEnumerable<string> GetAllProvidedCodes() => null;

        public void ReindexProvidedCodes()
        {
            var itemDb = (this.OwnerState as Sessions.TrackerState)?.Items;
            itemDb?.ReindexItem(this);
        }

        #region -- Static Methods ---

        public static ITrackableItem CreateItem(JObject data, IGamePackage package, Sessions.TrackerState state)
        {
            ItemBase instance = JsonTypeTagsAttribute.CreateInstanceForTypeTag<ItemBase>(data.GetValue<string>("type"));

            if (instance != null)
            {
                instance.OwnerState = state;
                instance.Name = data.GetValue<string>("name");
                instance.Capturable = data.GetValue<bool>("capturable", true);
                instance.MaskInput = data.GetValue<bool>("mask_input", false);
                instance.IgnoreUserInput = data.GetValue<bool>("ignore_user_input", false);
                instance.DisabledImageFilterSpec = data.GetValue<string>("disabled_image_filter", null);

                var phonetics = data["phonetic_substitutes"] as Newtonsoft.Json.Linq.JArray;
                if (phonetics != null)
                    instance.PhoneticSubstitutes = phonetics.Values<string>().Where(s => !string.IsNullOrWhiteSpace(s)).ToArray();

                instance.ParseDataInternal(data, package);
            }

            return instance;
        }

        #endregion

        #region --- Serialization ---

        protected abstract void ParseDataInternal(JObject data, IGamePackage package);

        protected virtual bool Save(JObject data) => false;
        protected virtual bool Load(JObject data) => true;

        bool ITrackableItem.Save(JObject data) => Save(data);
        bool ITrackableItem.Load(JObject data) => Load(data);

        #endregion
    }
}
