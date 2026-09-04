using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace EmoTracker.Core
{
    public abstract class ObservableObject : INotifyPropertyChanged, INotifyPropertyChanging, IDisposable
    {
        public event PropertyChangedEventHandler PropertyChanged;
        public event PropertyChangingEventHandler PropertyChanging;

        static int _suspendDepth = 0;
        static readonly object _suspendLock = new object();
        static Dictionary<ObservableObject, HashSet<string>> _pendingNotifications = null;

        public static IDisposable SuspendNotifications()
        {
            lock (_suspendLock)
            {
                if (_suspendDepth == 0)
                    _pendingNotifications = new Dictionary<ObservableObject, HashSet<string>>();
                _suspendDepth++;
            }
            return new NotificationSuspension();
        }

        static void ResumeNotifications()
        {
            Dictionary<ObservableObject, HashSet<string>> pending;
            lock (_suspendLock)
            {
                if (--_suspendDepth > 0)
                    return;
                pending = _pendingNotifications;
                _pendingNotifications = null;
            }
            if (pending != null)
                foreach (var kvp in pending)
                    foreach (var name in kvp.Value)
                        kvp.Key.FirePropertyChanged(name);
        }

        void FirePropertyChanged(string propertyName)
        {
            var pc = PropertyChanged;
            if (pc != null)
            {
                pc(this, new PropertyChangedEventArgs(propertyName));
                NotifyDependentProperties(pc, this.GetType(), propertyName);
            }
        }

        sealed class NotificationSuspension : IDisposable
        {
            bool _disposed;
            public void Dispose() { if (!_disposed) { _disposed = true; ResumeNotifications(); } }
        }

        void NotifyDependentProperties(PropertyChangedEventHandler handler, System.Type hostType, string propertyName)
        {
            PropertyInfo propInfo = hostType.GetProperty(propertyName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
            if (propInfo != null)
            {
                foreach (Attribute a in Attribute.GetCustomAttributes(propInfo, typeof(DependentPropertyAttribute)))
                {
                    handler(this, new PropertyChangedEventArgs((a as DependentPropertyAttribute).Property));
                    NotifyDependentProperties(handler, hostType, (a as DependentPropertyAttribute).Property);
                }
            }
        }

        void NotifyDependentProperties(PropertyChangingEventHandler handler, System.Type hostType, string propertyName)
        {
            PropertyInfo propInfo = hostType.GetProperty(propertyName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
            if (propInfo != null)
            {
                foreach (Attribute a in Attribute.GetCustomAttributes(propInfo, typeof(DependentPropertyAttribute)))
                {
                    handler(this, new PropertyChangingEventArgs((a as DependentPropertyAttribute).Property));
                    NotifyDependentProperties(handler, hostType, (a as DependentPropertyAttribute).Property);
                }
            }
        }

        protected virtual void NotifyPropertyChanged([CallerMemberName] string propertyName = null)
        {
            lock (_suspendLock)
            {
                if (_suspendDepth > 0)
                {
                    if (!_pendingNotifications.TryGetValue(this, out var names))
                        _pendingNotifications[this] = names = new HashSet<string>();
                    names.Add(propertyName);
                    return;
                }
            }
            FirePropertyChanged(propertyName);
        }

        protected virtual void NotifyPropertyChanging([CallerMemberName] string propertyName = null)
        {
            lock (_suspendLock)
            {
                if (_suspendDepth > 0)
                    return;
            }

            var pc = PropertyChanging;
            if (pc != null)
            {
                pc(this, new PropertyChangingEventArgs(propertyName));

                NotifyDependentProperties(pc, this.GetType(), propertyName);
            }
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
            IDisposable disposable = obj as IDisposable;
            if (disposable != null)
                disposable.Dispose();
        }

        protected void DisposeObjectAndDefault<T>(ref T obj)
        {
            try
            {
                IDisposable disposable = obj as IDisposable;
                if (disposable != null)
                    disposable.Dispose();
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
            foreach (T item in collection)
            {
                IDisposable d = item as IDisposable;
                if (d != null)
                    d.Dispose();
            }
        }
    }
}
