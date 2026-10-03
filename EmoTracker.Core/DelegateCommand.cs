using System;
using System.Threading.Tasks;
using System.Windows.Input;

namespace EmoTracker.Core
{
    public abstract class DelegateCommandBase : ICommand
    {
        private readonly Predicate<object> m_predicate;
        private bool m_isExecuting;

        public bool IsExecuting { get { return m_isExecuting; } }

        public event EventHandler CanExecuteChanged;

        protected DelegateCommandBase(Predicate<object> predicate)
        {
            m_predicate = predicate;
        }

        public abstract void Execute(object parameter);

        public bool CanExecute(object parameter)
        {
            if (m_isExecuting)
                return false;

            if (m_predicate == null)
                return true;

            return m_predicate(parameter);
        }

        public void RaiseCanExecuteChanged()
        {
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }

        protected void SetExecuting(bool value)
        {
            m_isExecuting = value;
            RaiseCanExecuteChanged();
        }
    }

    public class DelegateCommand : DelegateCommandBase
    {
        private readonly Action<object> m_action;

        public DelegateCommand(Action<object> action)
            : this(action, null)
        {
        }

        public DelegateCommand(Action<object> action, Predicate<object> predicate)
            : base(predicate)
        {
            m_action = action;
        }

        public override void Execute(object parameter)
        {
            SetExecuting(true);
            try
            {
                m_action(parameter);
            }
            finally
            {
                SetExecuting(false);
            }
        }
    }

    public class AsyncDelegateCommand : DelegateCommandBase
    {
        private readonly Func<object, Task> m_action;
        private readonly Action<Exception> m_onFailure;

        public AsyncDelegateCommand(Func<object, Task> action, Action<Exception> onFailure, Predicate<object> predicate = null)
            : base(predicate)
        {
            m_action = action;
            m_onFailure = onFailure;
        }

        // ICommand.Execute returns void, so this is where the task ends. A failure goes to the callback
        // instead of escaping into the dispatcher, where it would take the app down.
        public override async void Execute(object parameter)
        {
            SetExecuting(true);
            try
            {
                await m_action(parameter);
            }
            catch (Exception e)
            {
                m_onFailure(e);
            }
            finally
            {
                SetExecuting(false);
            }
        }
    }
}
