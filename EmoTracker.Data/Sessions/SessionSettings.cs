namespace EmoTracker.Data.Sessions;

public class SessionSettings : ModelTypeBase
{
    internal const bool DefaultIgnoreAllLogic = false;
    internal const bool DefaultDisplayAllLocations = false;
    internal const bool DefaultAlwaysAllowClearing = false;
    internal const bool DefaultAutoUnpinLocationsOnClear = true;
    internal const bool DefaultPinLocationsOnItemCapture = true;
    internal const bool DefaultMapEnabled = true;
    internal const bool DefaultSwapLeftRight = false;

    public bool IgnoreAllLogic
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnIgnoreAllLogicChanged();
            }
        }
    } = DefaultIgnoreAllLogic;

    public bool DisplayAllLocations
    {
        get;
        set => SetProperty(ref field, value);
    } = DefaultDisplayAllLocations;

    public bool AlwaysAllowClearing
    {
        get;
        set => SetProperty(ref field, value);
    } = DefaultAlwaysAllowClearing;

    public bool AutoUnpinLocationsOnClear
    {
        get;
        set => SetProperty(ref field, value);
    } = DefaultAutoUnpinLocationsOnClear;

    public bool PinLocationsOnItemCapture
    {
        get;
        set => SetProperty(ref field, value);
    } = DefaultPinLocationsOnItemCapture;

    public bool MapEnabled
    {
        get;
        set => SetProperty(ref field, value);
    } = DefaultMapEnabled;

    public bool SwapLeftRight
    {
        get;
        set => SetProperty(ref field, value);
    } = DefaultSwapLeftRight;

    protected void OnIgnoreAllLogicChanged()
    {
        var state = OwnerState;
        state?.Locations.RefreshAccessibility();
    }
}
