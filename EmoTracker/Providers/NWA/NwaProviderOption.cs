using EmoTracker.Core;
using EmoTracker.Data.AutoTracking;
using System.Collections.Generic;

namespace EmoTracker.Providers.NWA;

public class NwaProviderOption(
    string key,
    string displayName,
    ProviderOptionKind kind,
    object defaultValue,
    List<object> availableValues) : ObservableObject, IProviderOption
{
    object _value = defaultValue;
    readonly List<object> _availableValues = availableValues;

    public string Key { get; } = key;
    public string DisplayName { get; } = displayName;
    public ProviderOptionKind Kind { get; } = kind;
    public IReadOnlyList<object> AvailableValues => _availableValues;

    public object Value
    {
        get => _value;
        set => SetProperty(ref _value, value);
    }
}
