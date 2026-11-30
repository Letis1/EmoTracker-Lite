using System;
using System.Threading.Tasks;
using System.Windows.Input;

namespace EmoTracker.Core;

public abstract class DelegateCommandBase(Predicate<object> predicate) : ICommand
{
    readonly Predicate<object> _predicate = predicate;

    public bool IsExecuting { get; private set; }

    public event EventHandler CanExecuteChanged;

    public abstract void Execute(object parameter);

    public bool CanExecute(object parameter)
    {
        if (IsExecuting) { return false; }

        return _predicate == null || _predicate(parameter);
    }

    public void RaiseCanExecuteChanged()
    {
        CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }

    protected void SetExecuting(bool value)
    {
        IsExecuting = value;
        RaiseCanExecuteChanged();
    }
}

public class DelegateCommand(Action<object> action, Predicate<object> predicate) : DelegateCommandBase(predicate)
{
    readonly Action<object> _action = action;

    public DelegateCommand(Action<object> action)
        : this(action, null)
    {
    }

    public override void Execute(object parameter)
    {
        SetExecuting(true);
        try
        {
            _action(parameter);
        }
        finally
        {
            SetExecuting(false);
        }
    }
}

public class AsyncDelegateCommand(
    Func<object, Task> action,
    Action<Exception> onFailure,
    Predicate<object> predicate = null) : DelegateCommandBase(predicate)
{
    readonly Func<object, Task> _action = action;
    readonly Action<Exception> _onFailure = onFailure;

    // ICommand.Execute returns void, so this is where the task ends. A failure goes to the callback
    // instead of escaping into the dispatcher, where it would take the app down.
    public override async void Execute(object parameter)
    {
        SetExecuting(true);
        try
        {
            await _action(parameter);
        }
        catch (Exception e)
        {
            _onFailure(e);
        }
        finally
        {
            SetExecuting(false);
        }
    }
}
