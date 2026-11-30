using EmoTracker.Data.AutoTracking;
using EmoTracker.Data.Settings;
using EmoTracker.UI.Copies;
using EmoTracker.UI.Requests;
using System;
using System.ComponentModel;
using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Serilog;

namespace EmoTracker.UI;

public partial class AutoTrackerStatusView : UserControl
{
    public AutoTrackerStatusView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;

        if (this.FindControl<Button>("StatusButton") is { } button)
        {
            button.Click += StatusButton_Click;
            button.ContextMenu?.Opening += ContextMenu_Opening;
        }
    }

    AutoTrackerCopy _autoTracker;

    DispatcherTimer _pulseTimer;
    double _pulsePhase;
    static readonly Color PulseFrom = Color.Parse("#717171");
    static readonly Color PulseTo = Color.Parse("#53A893");

    void OnDataContextChanged(object sender, EventArgs e)
    {
        _autoTracker?.PropertyChanged -= AutoTracker_PropertyChanged;

        _autoTracker = DataContext as AutoTrackerCopy;

        _autoTracker?.PropertyChanged += AutoTracker_PropertyChanged;

        UpdateStatus();
    }

    void StatusButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.ContextMenu == null) { return; }

        RebuildContextMenu(button.ContextMenu);
        button.ContextMenu.Open(button);
    }

    void ContextMenu_Opening(object sender, CancelEventArgs e)
    {
        if (sender is ContextMenu menu)
        {
            RebuildContextMenu(menu);
        }
    }

    void AutoTracker_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(AutoTrackerCopy.Connected):
            case nameof(AutoTrackerCopy.Error):
            case nameof(AutoTrackerCopy.ActiveProvider):
            case nameof(AutoTrackerCopy.ActiveDevice):
            case nameof(AutoTrackerCopy.SelectedProvider):
            case nameof(AutoTrackerCopy.SelectedDevice):
                UpdateStatus();
                break;
        }
    }

    bool CanStartAutoTracking =>
        _autoTracker is { ActiveProvider: null }
        && _autoTracker.SelectedProvider != null
        && _autoTracker.SelectedDevice != null;

    void StartPulse()
    {
        if (_pulseTimer != null) { return; }

        _pulsePhase = 0.0;
        _pulseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        _pulseTimer.Tick += OnPulseTick;
        _pulseTimer.Start();
    }

    void StopPulse()
    {
        if (_pulseTimer == null) { return; }

        _pulseTimer.Stop();
        _pulseTimer.Tick -= OnPulseTick;
        _pulseTimer = null;
    }

    void OnPulseTick(object sender, EventArgs e)
    {
        _pulsePhase += 0.0125;
        if (_pulsePhase >= 1.0)
        {
            _pulsePhase -= 1.0;
        }

        var t = (Math.Sin(_pulsePhase * 2 * Math.PI) + 1.0) / 2.0;

        var r = (byte)(PulseFrom.R + (PulseTo.R - PulseFrom.R) * t);
        var g = (byte)(PulseFrom.G + (PulseTo.G - PulseFrom.G) * t);
        var b = (byte)(PulseFrom.B + (PulseTo.B - PulseFrom.B) * t);

        if (this.FindControl<TextBlock>("StatusIcon") is { } icon)
        {
            icon.Foreground = new SolidColorBrush(new Color(255, r, g, b));
        }
    }

    void UpdateStatus()
    {
        if (this.FindControl<Button>("StatusButton") is { } button)
        {
            ToolTip.SetTip(button, DescribeStatus());
        }

        if (this.FindControl<TextBlock>("StatusIcon") is not { } icon) { return; }

        if (_autoTracker == null)
        {
            StopPulse();
            icon.Foreground = SolidColorBrush.Parse("#717171");
            return;
        }

        if (_autoTracker.Error)
        {
            StopPulse();
            icon.Foreground = SolidColorBrush.Parse(ApplicationColors.Instance.StatusGenericError);
        }
        else if (!_autoTracker.Connected && _autoTracker.ActiveProvider != null)
        {
            StopPulse();
            icon.Foreground = SolidColorBrush.Parse(ApplicationColors.Instance.StatusGenericWarning);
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

    string DescribeStatus()
    {
        if (_autoTracker == null) { return "Auto Tracking"; }

        var provider = _autoTracker.ActiveProvider ?? _autoTracker.SelectedProvider;
        var device = _autoTracker.ActiveProvider != null
            ? _autoTracker.ActiveDevice
            : _autoTracker.SelectedDevice;
        var target = device != null && provider != null
            ? $"{provider.DisplayName}, {device.DisplayName}"
            : provider?.DisplayName;

        if (_autoTracker.Error)
        {
            return $"Auto Tracking: error ({target})";
        }

        if (_autoTracker.ActiveProvider != null && !_autoTracker.Connected)
        {
            return $"Auto Tracking: connecting to {target}";
        }

        if (_autoTracker.ActiveProvider != null)
        {
            return $"Auto Tracking: connected to {target}";
        }

        if (CanStartAutoTracking)
        {
            return $"Auto Tracking: ready to start with {target}";
        }

        return provider == null
            ? "Auto Tracking: no provider selected"
            : $"Auto Tracking: no device found for {provider.DisplayName}";
    }

    static MenuItem Heading(string text)
    {
        var item = new MenuItem { Header = text, IsEnabled = false };
        item.Classes.Add("section");
        return item;
    }

    static TextBlock CheckMark(bool isChecked)
    {
        return isChecked ? new TextBlock { Text = "\u2713" } : null;
    }

    void RebuildContextMenu(ContextMenu menu)
    {
        UpdateStatus();
        menu.Items.Clear();

        if (_autoTracker == null) { return; }

        menu.Items.Add(Heading("Connection"));
        menu.Items.Add(
            RequestItem(
                header: "Start",
                enabled: CanStartAutoTracking,
                description: "Starting auto tracking",
                work: model => Run(model.StartCommand, null)
            )
        );
        menu.Items.Add(
            RequestItem(
                header: "Stop",
                enabled: _autoTracker.ActiveProvider != null,
                description: "Stopping auto tracking",
                work: model => Run(model.StopCommand, null)
            )
        );

        menu.Items.Add(new Separator());
        menu.Items.Add(Heading("Provider"));
        foreach (var provider in _autoTracker.ApplicableProviders)
        {
            var providerItem = new MenuItem
            {
                Header = provider.DisplayName,
                Icon = CheckMark(provider == _autoTracker.SelectedProvider),
            };
            var capturedProvider = provider;
            providerItem.Click += (_, _) =>
            {
                Submit(
                    $"Selecting {capturedProvider.DisplayName}",
                    model => Run(model.SetProviderCommand, capturedProvider)
                );
            };
            menu.Items.Add(providerItem);
        }

        menu.Items.Add(new Separator());
        menu.Items.Add(Heading("Device"));
        var selected = _autoTracker.SelectedProvider;
        if (selected == null || selected.AvailableDevices.Count == 0)
        {
            menu.Items.Add(new MenuItem { Header = "No devices found", IsEnabled = false });
        }
        else
        {
            foreach (var device in selected.AvailableDevices)
            {
                var deviceItem = new MenuItem
                {
                    Header = device.DisplayName + (device.IsConnected ? " [Connected]" : ""),
                    Icon = CheckMark(device == selected.DefaultDevice),
                    IsEnabled = selected != _autoTracker.ActiveProvider,
                };
                var capturedDevice = device;
                deviceItem.Click += (_, _) =>
                {
                    Submit(
                        $"Selecting {capturedDevice.DisplayName}",
                        model => Run(model.SetDeviceCommand, capturedDevice)
                    );
                };
                menu.Items.Add(deviceItem);
            }
        }

        if (selected != null && selected.Options.Count > 0)
        {
            menu.Items.Add(new Separator());
            menu.Items.Add(Heading("Provider Options"));
            foreach (var option in selected.Options)
            {
                AddOptionMenuItem(menu, option);
            }
        }

        var defaultDevice = selected?.DefaultDevice;
        if (defaultDevice != null && defaultDevice.Options.Count > 0)
        {
            menu.Items.Add(new Separator());
            menu.Items.Add(Heading("Device Options"));
            foreach (var option in defaultDevice.Options)
            {
                AddOptionMenuItem(menu, option);
            }
        }

        if (defaultDevice != null && defaultDevice.Operations.Count > 0)
        {
            menu.Items.Add(new Separator());
            menu.Items.Add(Heading("Device Actions"));
            foreach (var operation in defaultDevice.Operations)
            {
                var opItem = new MenuItem
                {
                    Header = operation.DisplayName,
                    IsEnabled = operation.CanExecute,
                };
                var capturedOp = operation;
                opItem.Click += async (_, _) =>
                {
                    if (!capturedOp.CanExecute) { return; }

                    try
                    {
                        await capturedOp.ExecuteAsync();
                    }
                    catch (Exception ex)
                    {
                        Log.Warning("[AutoTracker] {Operation} failed: {Message}", capturedOp.DisplayName, ex.Message);
                    }
                };
                menu.Items.Add(opItem);
            }
        }
    }

    MenuItem RequestItem(string header, bool enabled, string description, Action<AutoTracker> work)
    {
        var item = new MenuItem { Header = header, IsEnabled = enabled };
        item.Click += (_, _) => Submit(description, work);
        return item;
    }

    void Submit(string description, Action<AutoTracker> work)
    {
        var model = _autoTracker?.Model;
        if (model == null) { return; }

        TrackerRequests.Submit(description, model, () => work(model));
    }

    static void Run(ICommand command, object parameter)
    {
        if (!command.CanExecute(parameter)) { return; }

        command.Execute(parameter);
    }

    void AddOptionMenuItem(ContextMenu menu, IProviderOption option)
    {
        if (option.Kind == ProviderOptionKind.Dropdown)
        {
            var optionMenu = new MenuItem { Header = option.DisplayName };
            foreach (var val in option.AvailableValues)
            {
                var valItem = new MenuItem
                {
                    Header = val.ToString(),
                    Icon = CheckMark(Equals(option.Value, val)),
                };
                var capturedVal = val;
                var capturedOption = option;
                valItem.Click += (_, _) =>
                {
                    Submit($"Changing {capturedOption.DisplayName}", _ => capturedOption.Value = capturedVal);
                };
                optionMenu.Items.Add(valItem);
            }

            menu.Items.Add(optionMenu);
        }
        else if (option.Kind == ProviderOptionKind.Toggle)
        {
            var toggleItem = new MenuItem
            {
                Header = option.DisplayName,
                Icon = CheckMark(Equals(option.Value, true)),
            };
            var capturedOption = option;
            toggleItem.Click += (_, _) =>
            {
                Submit(
                    $"Changing {capturedOption.DisplayName}",
                    _ => capturedOption.Value = !Equals(capturedOption.Value, true)
                );
            };
            menu.Items.Add(toggleItem);
        }
    }
}
