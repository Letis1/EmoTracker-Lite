using EmoTracker.Core;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Media;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;

namespace EmoTracker.Data.Items
{
    public class ToggleItem : ItemBase, IConsumingItem
    {
        ImageReference mInactiveIcon;
        ImageReference mActiveIcon;
        string mConsumedCode;
        CodeProvider mCodeProvider = new CodeProvider();

        private bool _loop;
        public bool Loop
        {
            get => _loop;
            set => SetProperty(ref _loop, value);
        }

        public string ConsumedCode => mConsumedCode;

        public ImageReference ActiveIcon
        {
            get { return mActiveIcon; }
            set
            {
                mActiveIcon = value;
                UpdateBaseIcon();
            }
        }

        private bool _active;
        public bool Active
        {
            get => _active;
            set
            {
                bool bFilteredValue = value;

                if (!string.IsNullOrWhiteSpace(mConsumedCode))
                {
                    var itemDb = this.OwnerState?.Items;
                    ConsumableItem provider = itemDb?.FindProvidingItemForCode(mConsumedCode) as ConsumableItem;
                    if (provider != null)
                    {
                        if (!_active && value)
                        {
                            if (!provider.Consume())
                                bFilteredValue = false;
                        }
                        else if (_active && !value)
                        {
                            if (!provider.Release())
                                bFilteredValue = true;
                        }
                    }
                }

                if (SetProperty(ref _active, bFilteredValue))
                    UpdateBaseIcon();
            }
        }

        private void UpdateBaseIcon()
        {
            PotentialIcon = mActiveIcon;

            if (Active)
                this.Icon = mActiveIcon;
            else
                this.Icon = mInactiveIcon;
        }

        public override void OnLeftClick()
        {
            if (Loop)
                Active = !Active;
            else
                Active = true;
        }

        public override void OnRightClick()
        {
            if (Loop)
                Active = !Active;
            else
                Active = false;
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

        internal void InitializePack(
            ImageReference activeIcon,
            ImageReference inactiveIcon,
            string codes,
            string consumedCode,
            bool loop,
            bool initiallyActive)
        {
            ActiveIcon = activeIcon;
            mInactiveIcon = inactiveIcon;
            Active = initiallyActive;
            UpdateBaseIcon();
            AddProvidedCodes(codes);
            mConsumedCode = consumedCode;
            Loop = loop;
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

        public bool GetPotentialConsumedItem(out string code, out uint count)
        {
            if (!Active && !string.IsNullOrWhiteSpace(ConsumedCode))
            {
                code = ConsumedCode;
                count = 1;
                return true;
            }

            code = null;
            count = 0;
            return false;
        }
    }
}
