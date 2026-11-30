using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace EmoTracker.Core;

public abstract class ObservableObject : INotifyPropertyChanged, INotifyPropertyChanging, IDisposable
{
    public event PropertyChangedEventHandler PropertyChanged;
    public event PropertyChangingEventHandler PropertyChanging;

    // Suspending holds back notifications raised on the suspending thread only.
    [ThreadStatic] static Dictionary<ObservableObject, HashSet<string>> _pendingNotifications;
    [ThreadStatic] static int _suspendDepth;

    public static IDisposable SuspendNotifications()
    {
        if (_suspendDepth == 0)
        {
            _pendingNotifications = [];
        }

        _suspendDepth++;
        return new NotificationSuspension();
    }

    static void ResumeNotifications()
    {
        if (--_suspendDepth > 0) { return; }

        var pending = _pendingNotifications;
        _pendingNotifications = null;
        if (pending != null)
        {
            foreach (var kvp in pending)
            {
                foreach (var name in kvp.Value)
                {
                    kvp.Key.FirePropertyChanged(name);
                }
            }
        }
    }

    void FirePropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    sealed class NotificationSuspension : IDisposable
    {
        bool _disposed;

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                ResumeNotifications();
            }
        }
    }

    protected virtual void NotifyPropertyChanged([CallerMemberName] string propertyName = null)
    {
        if (_suspendDepth > 0 && _pendingNotifications != null)
        {
            if (!_pendingNotifications.TryGetValue(this, out var names))
            {
                names = [];
                _pendingNotifications[this] = names;
            }

            names.Add(propertyName);
            return;
        }

        FirePropertyChanged(propertyName);
    }

    protected virtual void NotifyPropertyChanging([CallerMemberName] string propertyName = null)
    {
        if (_suspendDepth > 0) { return; }

        PropertyChanging?.Invoke(this, new PropertyChangingEventArgs(propertyName));
    }

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
    {
        if (!EqualityComparer<T>.Default.Equals(field, value))
        {
            NotifyPropertyChanging(propertyName);
            field = value;
            NotifyPropertyChanged(propertyName);

            return true;
        }

        return false;
    }

    protected void ForceSetProperty<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
    {
        NotifyPropertyChanging(propertyName);
        field = value;
        NotifyPropertyChanged(propertyName);
    }

    public void ForceRefreshProperty(string propertyName = null)
    {
        NotifyPropertyChanged(propertyName);
    }

    public virtual void Dispose()
    {
    }

    protected void DisposeObject(object obj)
    {
        var disposable = obj as IDisposable;
        disposable?.Dispose();
    }

    protected void DisposeObjectAndDefault<T>(ref T obj)
    {
        try
        {
            var disposable = obj as IDisposable;
            disposable?.Dispose();
        }
        catch
        {
        }
        finally
        {
            obj = default(T);
        }
    }

    protected void DisposeCollection<T>(IEnumerable<T> collection)
    {
        foreach (var item in collection)
        {
            var d = item as IDisposable;
            d?.Dispose();
        }
    }
}
