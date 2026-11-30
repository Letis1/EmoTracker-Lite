using EmoTracker.Data.AutoTracking;
using System;
using System.Threading.Tasks;

namespace EmoTracker.Providers.SNI;

public class SniProviderOperation(
    string key,
    string displayName,
    Func<bool> canExecute,
    Func<Task> execute) : IProviderOperation
{
    readonly Func<bool> _canExecute = canExecute;
    readonly Func<Task> _execute = execute;

    public string Key { get; } = key;
    public string DisplayName { get; } = displayName;
    public bool CanExecute => _canExecute();

    public Task ExecuteAsync()
    {
        return _execute();
    }
}
