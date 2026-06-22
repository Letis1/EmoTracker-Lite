using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Media;

namespace EmoTracker.Data.Items
{
    [JsonTypeTags("consumable")]
    public class ConsumableItem : ItemBase
    {
        ImageReference mEmptyIcon;
        ImageReference mFullIcon;
        CodeProvider mCodeProvider = new CodeProvider();

        private bool _swapActions;
        public bool SwapActions
        {
            get => _swapActions;
            set => SetProperty(ref _swapActions, value);
        }

        private bool _displayAsFractionOfMax;
        public bool DisplayAsFractionOfMax
        {
            get => _displayAsFractionOfMax;
            set
            {
                if (SetProperty(ref _displayAsFractionOfMax, value))
                    UpdateBadgeAndIcon();
            }
        }

        private int _acquiredCount;
        public int AcquiredCount
        {
            get => _acquiredCount;
            set
            {
                int filteredValue = Math.Min(Math.Max(Math.Max(value, ConsumedCount), MinCount), MaxCount);
                if (SetProperty(ref _acquiredCount, filteredValue))
                {
                    NotifyPropertyChanged("AvailableCount");
                    UpdateBadgeAndIcon();
                    var locDb = (this.OwnerState as Sessions.TrackerState)?.Locations;
                    locDb?.RefreshAccessibility();
                }
            }
        }

        private int _consumedCount;
        public int ConsumedCount
        {
            get => _consumedCount;
            set
            {
                int filteredValue = Math.Max(Math.Min(value, AvailableCount), 0);
                if (SetProperty(ref _consumedCount, filteredValue))
                {
                    NotifyPropertyChanged("AvailableCount");
                    UpdateBadgeAndIcon();
                    var locDb = (this.OwnerState as Sessions.TrackerState)?.Locations;
                    locDb?.RefreshAccessibility();
                }
            }
        }

        public int AvailableCount => AcquiredCount - ConsumedCount;

        private int _countIncrement = 1;
        public int CountIncrement
        {
            get => _countIncrement;
            set => SetProperty(ref _countIncrement, value);
        }

        private int _minCount;
        public int MinCount
        {
            get => _minCount;
            set
            {
                if (_minCount != value)
                {
                    NotifyPropertyChanging();
                    _minCount = value;
                    AcquiredCount = AcquiredCount;
                    ConsumedCount = ConsumedCount;
                    UpdateBadgeAndIcon();
                    NotifyPropertyChanged();
                }
            }
        }

        private int _maxCount = int.MaxValue;
        public int MaxCount
        {
            get => _maxCount;
            set
            {
                if (_maxCount != value)
                {
                    NotifyPropertyChanging();
                    _maxCount = value;
                    AcquiredCount = AcquiredCount;
                    ConsumedCount = ConsumedCount;
                    UpdateBadgeAndIcon();
                    NotifyPropertyChanged();
                }
            }
        }

        public override bool CanProvideCode(string code)
        {
            return mCodeProvider.ProvidesCode(code);
        }

        public override IEnumerable<string> GetAllProvidedCodes() => mCodeProvider.ProvidedCodes;

        public override uint ProvidesCode(string code)
        {
            if (AvailableCount > 0 && mCodeProvider.ProvidesCode(code))
                return (uint)AvailableCount;

            return 0;
        }

        public override void AdvanceToCode(string code = null)
        {
            OnLeftClick();
        }

        public override void OnLeftClick()
        {
            if (!SwapActions)
                Increment();
            else
                Decrement();
        }

        public int Increment(int count = 1)
        {
            int newCount = Math.Min(MaxCount, Math.Max(MinCount, AcquiredCount + (CountIncrement * count)));
            AcquiredCount = newCount;
            return newCount;
        }

        public int Decrement(int count = 1)
        {
            int newCount = Math.Min(MaxCount, Math.Max(MinCount, AcquiredCount - (CountIncrement * count)));
            AcquiredCount = newCount;
            return newCount;
        }

        public override void OnRightClick()
        {
            if (!SwapActions)
                Decrement();
            else
                Increment();
        }

        public bool Consume(int quantity = 1)
        {
            if (AvailableCount >= quantity)
            {
                ConsumedCount += quantity;
                return true;
            }

            return false;
        }

        public bool Release(int quantity = 1)
        {
            if (ConsumedCount >= quantity)
            {
                ConsumedCount -= quantity;
                return true;
            }

            return false;
        }

        protected void UpdateBadgeAndIcon()
        {
            if (AvailableCount == 0)
            {
                Icon = AcquiredCount > 0 ? mFullIcon : mEmptyIcon;
                BadgeText = null;
            }
            else
            {
                Icon = mFullIcon;
                if (!DisplayAsFractionOfMax)
                    BadgeText = AvailableCount.ToString();
                else
                    BadgeText = string.Format("{0}/{1}", AvailableCount.ToString(), MaxCount.ToString());
            }

            if (AcquiredCount >= MaxCount)
                BadgeTextColor = "#00ff00";
            else
                BadgeTextColor = "WhiteSmoke";
        }

        #region Serialization

        protected override void ParseDataInternal(JObject data, IGamePackage package)
        {
            mCodeProvider.Clear();
            mCodeProvider.AddCodes(data.GetValue<string>("codes"));

            var pi = (this.OwnerState as Sessions.TrackerState)?.PackageInstance;
            mFullIcon = ImageReference.FromPackRelativePath(pi, data.GetValue<string>("img"), data.GetValue<string>("img_mods"));

            mEmptyIcon = ImageReference.FromPackRelativePath(pi, data.GetValue<string>("disabled_img"), data.GetValue<string>("disabled_img_mods") ?? DisabledImageFilterSpec);
            if (mEmptyIcon == null)
                mEmptyIcon = ImageReference.FromImageReference(mFullIcon, data.GetValue<string>("disabled_img_mods") ?? DisabledImageFilterSpec);

            MaxCount = data.GetValue<int>("max_quantity", int.MaxValue);
            MinCount = data.GetValue<int>("min_quantity", 0);
            AcquiredCount = data.GetValue<int>("initial_quantity", 0);
            CountIncrement = data.GetValue<int>("increment", 1);

            SwapActions = data.GetValue<bool>("swap_actions", false);
            DisplayAsFractionOfMax = data.GetValue<bool>("display_as_fraction_of_max", false);

            UpdateBadgeAndIcon();
        }

        protected override bool Save(JObject data)
        {
            data["acquired_count"] = AcquiredCount;
            data["consumed_count"] = ConsumedCount;
            data["max_count"] = MaxCount;
            data["min_count"] = MinCount;

            return true;
        }

        protected override bool Load(JObject data)
        {
            int acquired = data.GetValue<int>("acquired_count", -1);
            int consumed = data.GetValue<int>("consumed_count", -1);

            if (acquired < 0 || consumed < 0)
                return false;

            AcquiredCount = acquired;
            ConsumedCount = consumed;

            MaxCount = data.GetValue<int>("max_count", MaxCount);
            MinCount = data.GetValue<int>("min_count", MinCount);

            return true;
        }

        #endregion
    }
}
