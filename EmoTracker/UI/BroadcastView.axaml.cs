using EmoTracker.UI.Ndi;
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;

namespace EmoTracker.UI;

public partial class BroadcastView : Window
{
    bool _closed;

    public BroadcastView()
    {
        InitializeComponent();

        DataContext = ApplicationModel.Instance.BroadcastLayout;
        ApplicationModel.Instance.PropertyChanged += OnBroadcastLayoutChanged;
        NdiHost.NdiName = "EmoTracker Lite Broadcast";
        Title = "EmoTracker Lite - Broadcast View";

        NdiHost.PropertyChanged += NdiHost_PropertyChanged;
        UpdateNdiStatus();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.F5)
        {
            ApplicationModel.Instance.RefreshCommand.Execute(null);
            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        _closed = true;
        ApplicationModel.Instance.PropertyChanged -= OnBroadcastLayoutChanged;
        NdiHost.PropertyChanged -= NdiHost_PropertyChanged;
        NdiHost.Dispose();
        UpdateNdiStatus();
        base.OnClosing(e);
    }

    void OnBroadcastLayoutChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ApplicationModel.BroadcastLayout))
        {
            DataContext = ApplicationModel.Instance.BroadcastLayout;
        }
    }

    void NdiHost_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(NdiSendContainer.IsSendPaused))
        {
            UpdateNdiStatus();
        }
    }

    void UpdateNdiStatus()
    {
        ApplicationModel.Instance.IsSendingNdi = !_closed && !NdiHost.IsSendPaused;
    }
}
