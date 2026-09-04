using Avalonia.Controls;
using Avalonia.Input;
using EmoTracker.Data;
using EmoTracker.Extensions;
using EmoTracker.Extensions.NDI;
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
            NDIHost.NdiName = "EmoTracker Broadcast";
            Title = "EmoTracker: Broadcast View";

            NDIHost.NdiEnabled = !ApplicationSettings.Instance.EnableBackgroundNdi;

            if (NDIHost.NdiEnabled)
            {
                NDIHost.PropertyChanged += NDIHost_PropertyChanged;
                UpdateNDIExtensionStatus();
            }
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
            if (NDIHost.NdiEnabled)
            {
                NDIHost.Dispose();
                UpdateNDIExtensionStatus();
            }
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
                UpdateNDIExtensionStatus();
        }

        private void UpdateNDIExtensionStatus()
        {
            if (!NDIHost.NdiEnabled)
                return;

            ApplicationModel.Instance.Ndi.Active = !_closed && !NDIHost.IsSendPaused;
        }
    }
}
