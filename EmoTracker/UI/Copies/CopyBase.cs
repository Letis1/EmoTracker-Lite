using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace EmoTracker.UI
{
    public abstract class CopyBase : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        protected void Set<T>(ref T field, T value, string propertyName)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
                return;

            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        // Snapshots always carry new lists, so equal contents must not count as a change.
        protected void SetList<T>(ref IReadOnlyList<T> field, IReadOnlyList<T> value, string propertyName)
        {
            if (field != null && value != null && field.SequenceEqual(value))
                return;

            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
