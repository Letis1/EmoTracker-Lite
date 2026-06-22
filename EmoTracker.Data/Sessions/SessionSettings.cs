using EmoTracker.Core.DataModel;

namespace EmoTracker.Data.Sessions
{
    public class SessionSettings : ModelTypeBase
    {
        internal const bool DefaultIgnoreAllLogic = false;
        internal const bool DefaultDisplayAllLocations = false;
        internal const bool DefaultAlwaysAllowClearing = false;
        internal const bool DefaultAutoUnpinLocationsOnClear = true;
        internal const bool DefaultPinLocationsOnItemCapture = true;
        internal const bool DefaultMapEnabled = true;
        internal const bool DefaultSwapLeftRight = false;

        private bool _ignoreAllLogic = DefaultIgnoreAllLogic;
        public bool IgnoreAllLogic
        {
            get => _ignoreAllLogic;
            set
            {
                if (SetProperty(ref _ignoreAllLogic, value))
                    OnIgnoreAllLogicChanged();
            }
        }

        private bool _displayAllLocations = DefaultDisplayAllLocations;
        public bool DisplayAllLocations
        {
            get => _displayAllLocations;
            set => SetProperty(ref _displayAllLocations, value);
        }

        private bool _alwaysAllowClearing = DefaultAlwaysAllowClearing;
        public bool AlwaysAllowClearing
        {
            get => _alwaysAllowClearing;
            set => SetProperty(ref _alwaysAllowClearing, value);
        }

        private bool _autoUnpinLocationsOnClear = DefaultAutoUnpinLocationsOnClear;
        public bool AutoUnpinLocationsOnClear
        {
            get => _autoUnpinLocationsOnClear;
            set => SetProperty(ref _autoUnpinLocationsOnClear, value);
        }

        private bool _pinLocationsOnItemCapture = DefaultPinLocationsOnItemCapture;
        public bool PinLocationsOnItemCapture
        {
            get => _pinLocationsOnItemCapture;
            set => SetProperty(ref _pinLocationsOnItemCapture, value);
        }

        private bool _mapEnabled = DefaultMapEnabled;
        public bool MapEnabled
        {
            get => _mapEnabled;
            set => SetProperty(ref _mapEnabled, value);
        }

        private bool _swapLeftRight = DefaultSwapLeftRight;
        public bool SwapLeftRight
        {
            get => _swapLeftRight;
            set => SetProperty(ref _swapLeftRight, value);
        }

        protected void OnIgnoreAllLogicChanged()
        {
            var state = OwnerState as TrackerState;
            state?.Locations.RefreshAccessibility();
        }
    }
}
