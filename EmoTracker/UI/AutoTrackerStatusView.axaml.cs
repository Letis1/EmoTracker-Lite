using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using EmoTracker.Data.AutoTracking;
using EmoTracker.Data.Settings;
using System;
using System.ComponentModel;

namespace EmoTracker.UI
{
    public partial class AutoTrackerStatusView : UserControl
    {
        public AutoTrackerStatusView()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
        }

        private AutoTracker _autoTracker;

        private DispatcherTimer _pulseTimer;
        private double _pulsePhase = 0.0;
        private static readonly Color PulseFrom = Color.Parse("#717171");
        private static readonly Color PulseTo = Color.Parse("#53A893");

        private void OnDataContextChanged(object sender, EventArgs e)
        {
            if (_autoTracker != null)
                _autoTracker.PropertyChanged -= AutoTracker_PropertyChanged;

            _autoTracker = DataContext as AutoTracker;

            if (_autoTracker != null)
                _autoTracker.PropertyChanged += AutoTracker_PropertyChanged;

            UpdateStatusColor();
            AttachContextMenuHandler();
        }

        private void AttachContextMenuHandler()
        {
            var grid = this.Content as Grid;
            if (grid?.ContextMenu != null)
            {
                grid.ContextMenu.Opening -= ContextMenu_Opening;
                grid.ContextMenu.Opening += ContextMenu_Opening;
            }
        }

        private void ContextMenu_Opening(object sender, CancelEventArgs e)
        {
            RebuildContextMenu();
        }

        private void AutoTracker_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            switch (e.PropertyName)
            {
                case nameof(AutoTracker.Connected):
                case nameof(AutoTracker.Error):
                case nameof(AutoTracker.ActiveProvider):
                case nameof(AutoTracker.SelectedProvider):
                    UpdateStatusColor();
                    break;
            }
        }

        private bool CanStartAutoTracking =>
            _autoTracker != null &&
            _autoTracker.ActiveProvider == null &&
            _autoTracker.SelectedProvider != null &&
            _autoTracker.SelectedProvider.DefaultDevice != null;

        private void StartPulse()
        {
            if (_pulseTimer != null)
                return;

            _pulsePhase = 0.0;
            _pulseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            _pulseTimer.Tick += OnPulseTick;
            _pulseTimer.Start();
        }

        private void StopPulse()
        {
            if (_pulseTimer == null)
                return;

            _pulseTimer.Stop();
            _pulseTimer.Tick -= OnPulseTick;
            _pulseTimer = null;
        }

        private void OnPulseTick(object sender, EventArgs e)
        {
            _pulsePhase += 0.0125;
            if (_pulsePhase >= 1.0)
                _pulsePhase -= 1.0;

            double t = (Math.Sin(_pulsePhase * 2 * Math.PI) + 1.0) / 2.0;

            byte r = (byte)(PulseFrom.R + (PulseTo.R - PulseFrom.R) * t);
            byte g = (byte)(PulseFrom.G + (PulseTo.G - PulseFrom.G) * t);
            byte b = (byte)(PulseFrom.B + (PulseTo.B - PulseFrom.B) * t);

            if (this.FindControl<TextBlock>("StatusIcon") is TextBlock icon)
                icon.Foreground = new SolidColorBrush(new Color(255, r, g, b));
        }

        private void UpdateStatusColor()
        {
            if (this.FindControl<TextBlock>("StatusIcon") is not TextBlock icon)
                return;

            if (_autoTracker == null)
            {
                StopPulse();
                icon.Foreground = SolidColorBrush.Parse("#717171");
                return;
            }

            if (_autoTracker.Error)
            {
                StopPulse();
                icon.Foreground = SolidColorBrush.Parse(ApplicationColors.Instance.Status_Generic_Error);
            }
            else if (!_autoTracker.Connected && _autoTracker.ActiveProvider != null)
            {
                StopPulse();
                icon.Foreground = SolidColorBrush.Parse(ApplicationColors.Instance.Status_Generic_Warning);
            }
            else if (_autoTracker.ActiveProvider != null)
            {
                StopPulse();
                icon.Foreground = new SolidColorBrush(Color.Parse("#35e0b5"));
            }
            else if (CanStartAutoTracking)
            {
                StartPulse();
            }
            else
            {
                StopPulse();
                icon.Foreground = SolidColorBrush.Parse("#717171");
            }
        }

        private void RebuildContextMenu()
        {
            if (_autoTracker == null)
                return;

            var grid = this.Content as Grid;
            if (grid?.ContextMenu == null)
                return;

            var menu = grid.ContextMenu;
            menu.Items.Clear();

            menu.Items.Add(new MenuItem { Header = "Start", Command = _autoTracker.StartCommand });
            menu.Items.Add(new MenuItem { Header = "Stop", Command = _autoTracker.StopCommand });
            menu.Items.Add(new Separator());

            var providerMenu = new MenuItem { Header = "Provider" };
            foreach (var provider in _autoTracker.ApplicableProviders)
            {
                var isSelected = provider == _autoTracker.SelectedProvider;
                var providerItem = new MenuItem
                {
                    Header = provider.DisplayName,
                    Icon = isSelected ? new TextBlock { Text = "\u2713" } : null
                };
                var capturedProvider = provider;
                providerItem.Click += (s, e) =>
                {
                    if (_autoTracker.SetProviderCommand.CanExecute(capturedProvider))
                        _autoTracker.SetProviderCommand.Execute(capturedProvider);
                };
                providerMenu.Items.Add(providerItem);
            }
            menu.Items.Add(providerMenu);

            var deviceMenu = new MenuItem { Header = "Device" };
            if (_autoTracker.SelectedProvider != null)
            {
                foreach (var device in _autoTracker.SelectedProvider.AvailableDevices)
                {
                    var isDefault = device == _autoTracker.SelectedProvider.DefaultDevice;
                    string status = device.IsConnected ? " [Connected]" : "";
                    var deviceItem = new MenuItem
                    {
                        Header = device.DisplayName + status,
                        Icon = isDefault ? new TextBlock { Text = "\u2713" } : null
                    };
                    var capturedDevice = device;
                    deviceItem.Click += (s, e) =>
                    {
                        if (_autoTracker.SetDeviceCommand.CanExecute(capturedDevice))
                            _autoTracker.SetDeviceCommand.Execute(capturedDevice);
                    };
                    deviceMenu.Items.Add(deviceItem);
                }
            }
            menu.Items.Add(deviceMenu);

            if (_autoTracker.SelectedProvider != null && _autoTracker.SelectedProvider.Options.Count > 0)
            {
                menu.Items.Add(new Separator());

                foreach (var option in _autoTracker.SelectedProvider.Options)
                {
                    AddOptionMenuItem(menu, option);
                }
            }

            if (_autoTracker.SelectedProvider?.DefaultDevice != null && _autoTracker.SelectedProvider.DefaultDevice.Options.Count > 0)
            {
                menu.Items.Add(new Separator());

                foreach (var option in _autoTracker.SelectedProvider.DefaultDevice.Options)
                {
                    AddOptionMenuItem(menu, option);
                }
            }

            if (_autoTracker.SelectedProvider?.DefaultDevice != null && _autoTracker.SelectedProvider.DefaultDevice.Operations.Count > 0)
            {
                menu.Items.Add(new Separator());

                foreach (var operation in _autoTracker.SelectedProvider.DefaultDevice.Operations)
                {
                    var opItem = new MenuItem
                    {
                        Header = operation.DisplayName,
                        IsEnabled = operation.CanExecute
                    };
                    var capturedOp = operation;
                    opItem.Click += async (s, e) =>
                    {
                        if (capturedOp.CanExecute)
                            await capturedOp.ExecuteAsync();
                    };
                    menu.Items.Add(opItem);
                }
            }
        }

        private void AddOptionMenuItem(ContextMenu menu, IProviderOption option)
        {
            if (option.Kind == ProviderOptionKind.Dropdown)
            {
                var optionMenu = new MenuItem { Header = option.DisplayName };
                foreach (var val in option.AvailableValues)
                {
                    var isActive = Equals(option.Value, val);
                    var valItem = new MenuItem
                    {
                        Header = val.ToString(),
                        Icon = isActive ? new TextBlock { Text = "\u2713" } : null
                    };
                    var capturedVal = val;
                    var capturedOption = option;
                    valItem.Click += (s, e) => { capturedOption.Value = capturedVal; };
                    optionMenu.Items.Add(valItem);
                }
                menu.Items.Add(optionMenu);
            }
            else if (option.Kind == ProviderOptionKind.Toggle)
            {
                var toggleItem = new MenuItem
                {
                    Header = option.DisplayName,
                    Icon = Equals(option.Value, true) ? new TextBlock { Text = "\u2713" } : null
                };
                var capturedOption = option;
                toggleItem.Click += (s, e) => { capturedOption.Value = !Equals(capturedOption.Value, true); };
                menu.Items.Add(toggleItem);
            }
        }
    }
}
