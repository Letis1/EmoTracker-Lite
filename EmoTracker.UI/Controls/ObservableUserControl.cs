using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Controls;

namespace EmoTracker.UI.Controls;

public class ObservableUserControl : UserControl
{
    public new event PropertyChangedEventHandler PropertyChanged;

    protected void NotifyPropertyChanged([CallerMemberName] string propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
    {
        if (!Equals(field, value))
        {
            field = value;
            NotifyPropertyChanged(propertyName);
            return true;
        }

        return false;
    }
}
