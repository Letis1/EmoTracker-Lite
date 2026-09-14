using Avalonia.Controls;
using Avalonia.Input;
using EmoTracker.UI.Ndi;
using System;
using System.ComponentModel;

namespace EmoTracker.UI
{
    public partial class BroadcastView : Window
    {
        private bool _closed;

        public BroadcastView()
        {
            InitializeComponent();

            DataContext = ApplicationModel.Instance.BroadcastLayout;
            ApplicationModel.Instance.PropertyChanged += OnBroadcastLayoutChanged;
            NDIHost.NdiName = "EmoTracker Lite Broadcast";
            Title = "EmoTracker Lite - Broadcast View";

            NDIHost.PropertyChanged += NDIHost_PropertyChanged;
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
            NDIHost.PropertyChanged -= NDIHost_PropertyChanged;
            NDIHost.Dispose();
            UpdateNdiStatus();
            base.OnClosing(e);
        }

        private void OnBroadcastLayoutChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ApplicationModel.BroadcastLayout))
                DataContext = ApplicationModel.Instance.BroadcastLayout;
        }

        private void NDIHost_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(NdiSendContainer.IsSendPaused))
                UpdateNdiStatus();
        }

        private void UpdateNdiStatus()
        {
            ApplicationModel.Instance.IsSendingNdi = !_closed && !NDIHost.IsSendPaused;
        }
    }
}
