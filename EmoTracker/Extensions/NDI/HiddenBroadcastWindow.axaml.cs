using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using EmoTracker.Extensions;
using Serilog;
using System;
using System.ComponentModel;

namespace EmoTracker.Extensions.NDI
{
    public partial class HiddenBroadcastWindow : Window
    {
        private static readonly PixelPoint OffScreenPosition = new(-32000, -32000);

        private TopLevel _renderDriver;
        private bool _renderLoopActive;
        private readonly Avalonia.Controls.Window _hostWindow;

        public HiddenBroadcastWindow() : this(null) { }

        public HiddenBroadcastWindow(Avalonia.Controls.Window hostWindow)
        {
            InitializeComponent();
            _hostWindow = hostWindow;

            DataContext = ApplicationModel.Instance.BroadcastLayout;
            ApplicationModel.Instance.PropertyChanged += OnBroadcastLayoutChanged;
            NDIHost.NdiName = "EmoTracker Broadcast";

            NDIHost.PropertyChanged += OnNdiHostPropertyChanged;

            Opened += OnOpened;
        }

        private void OnBroadcastLayoutChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ApplicationModel.BroadcastLayout))
                DataContext = ApplicationModel.Instance.BroadcastLayout;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            e.Handled = true;
        }

        protected override void OnClosing(WindowClosingEventArgs e)
        {
            _renderLoopActive = false;
            _renderDriver = null;
            Opened -= OnOpened;
            ApplicationModel.Instance.PropertyChanged -= OnBroadcastLayoutChanged;
            NDIHost.PropertyChanged -= OnNdiHostPropertyChanged;
            NDIHost.Dispose();
            UpdateExtensionStatus(active: false);
            base.OnClosing(e);
        }

        private void OnOpened(object sender, System.EventArgs e)
        {
            Position = OffScreenPosition;
            StartRenderTickLoop();
        }

        private void OnNdiHostPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(NdiSendContainer.IsSendPaused))
                UpdateExtensionStatus(active: !NDIHost.IsSendPaused);
        }

        private void UpdateExtensionStatus(bool active)
            => ApplicationModel.Instance.Ndi.Active = active;

        private void StartRenderTickLoop()
        {
            _renderDriver = ResolveRenderDriverTopLevel();
            if (_renderDriver == null)
            {
                Log.Warning("[NDI] HiddenBroadcastWindow: no main window TopLevel to drive captures.");
                return;
            }

            Log.Information("[NDI] HiddenBroadcastWindow: driving captures from main window render loop.");
            _renderLoopActive = true;
            ScheduleNextRenderTick();
        }

        private void ScheduleNextRenderTick()
        {
            if (!_renderLoopActive || _renderDriver == null)
                return;

            _renderDriver.RequestAnimationFrame(_ => OnRenderTick());
        }

        private async void OnRenderTick()
        {
            if (!_renderLoopActive)
                return;

            try
            {
                await NDIHost.TriggerCaptureAsync();
            }
            catch
            {
            }
            finally
            {
                ScheduleNextRenderTick();
            }
        }

        private TopLevel ResolveRenderDriverTopLevel()
        {
            if (_hostWindow != null) return _hostWindow;
            var lifetime = Application.Current?.ApplicationLifetime
                as IClassicDesktopStyleApplicationLifetime;
            return lifetime?.MainWindow;
        }
    }
}
