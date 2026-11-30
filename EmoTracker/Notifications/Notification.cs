using EmoTracker.Core;
using EmoTracker.Data.Scripting;
using System;

namespace EmoTracker.Notifications;

public abstract class Notification : ObservableObject
{
    public NotificationType Type
    {
        get;
        set => SetProperty(ref field, value);
    } = NotificationType.Message;

    public DateTime ExpirationTime
    {
        get;
        set => SetProperty(ref field, value);
    }

    public bool Expired
    {
        get;
        set => SetProperty(ref field, value);
    } = false;

    public DelegateCommand ForceExpireCommand { get; }

    protected Notification(int timeout)
    {
        if (timeout < 0)
        {
            ExpirationTime = DateTime.Now.AddSeconds(10);
        }
        else if (timeout > 0)
        {
            ExpirationTime = DateTime.Now.AddMilliseconds(timeout);
        }
        else
        {
            ExpirationTime = DateTime.MaxValue;
        }

        ForceExpireCommand = new DelegateCommand(ForceExpireNotification);
    }

    public event EventHandler ForceExpired;

    void ForceExpireNotification(object obj)
    {
        ExpirationTime = DateTime.Now;
        Expired = true;
        ForceExpired?.Invoke(this, EventArgs.Empty);
    }
}
