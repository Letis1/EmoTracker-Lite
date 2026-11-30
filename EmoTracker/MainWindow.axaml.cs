using EmoTracker.Data;
using EmoTracker.Data.Layout;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Scripting;
using EmoTracker.Data.Sessions;
using EmoTracker.UI;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Orientation = Avalonia.Layout.Orientation;
using TextBlock = Avalonia.Controls.TextBlock;
using VerticalAlignment = Avalonia.Layout.VerticalAlignment;

namespace EmoTracker;

public partial class MainWindow : Window
{
    bool _isRestoreClosing = false;

    public MainWindow()
    {
        InitializeComponent();

        ApplicationModel.Instance.Initialize();
        ApplicationModel.Instance.MainWindow = this;
        DataContext = ApplicationModel.Instance;
        ApplicationModel.Instance.PropertyChanged += AllowResizePropertyChanged;
        ApplicationModel.Instance.PropertyChanged += OnPrimaryStateChanged;

        UiStallMonitor.Start();
        _stateBackingLayoutViews = ApplicationModel.Instance.PrimaryState;
        RebindActiveStateAllowResize();

        if (ApplicationSettings.Instance.InitialWidth >= 0.0)
        {
            Width = ApplicationSettings.Instance.InitialWidth;
        }

        if (ApplicationSettings.Instance.InitialHeight >= 0.0)
        {
            Height = ApplicationSettings.Instance.InitialHeight;
        }

        if (!double.IsNaN(ApplicationSettings.Instance.InitialX) &&
            !double.IsNaN(ApplicationSettings.Instance.InitialY))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = new PixelPoint(
                (int)ApplicationSettings.Instance.InitialX,
                (int)ApplicationSettings.Instance.InitialY);
        }

        Loaded += MainWindow_Loaded;
        AddHandler(KeyDownEvent, MainWindow_KeyDown, RoutingStrategies.Tunnel);
        PointerWheelChanged += MainWindow_PointerWheelChanged;

        Closed += (_, __) =>
        {
            ApplicationModel.Instance.PropertyChanged -= OnPrimaryStateChanged;
            CloseBroadcastView();
        };

        RefreshTrackerLayout();
        UpdateResizeMode();
    }

    async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= MainWindow_Loaded;
        EnsureWindowIsOnScreen();

        if (ApplicationSettings.Instance.InitialMaximized)
        {
            WindowState = WindowState.Maximized;
        }

        WireMenuButton("SettingsButton", PopulateMenu);

        var (_, message) = await ApplicationModel.Instance.LoadDefaultPackageAsync();
        if (!string.IsNullOrWhiteSpace(message))
        {
            ApplicationModel.Instance.PushMarkdownNotification(NotificationType.Error, message);
        }

        Dispatcher.UIThread.Post(() =>
        {
            TrackerLayout?.Focus();
        });
    }

    void EnsureWindowIsOnScreen()
    {
        var screens = Screens;
        if (screens.ScreenCount == 0) { return; }

        var pos = Position;
        var onAnyScreen = false;

        foreach (var screen in screens.All)
        {
            var bounds = screen.WorkingArea;
            if (pos.X + 50 > bounds.X && pos.X < bounds.X + bounds.Width &&
                pos.Y >= bounds.Y && pos.Y < bounds.Y + bounds.Height)
            {
                onAnyScreen = true;
                break;
            }
        }

        if (!onAnyScreen)
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var primary = screens.Primary ?? screens.All[0];
            var wa = primary.WorkingArea;
            var scaling = primary.Scaling;
            Position = new PixelPoint(
                wa.X + (int)((wa.Width - Width * scaling) / 2),
                wa.Y + (int)((wa.Height - Height * scaling) / 2));
        }
    }

    void WireMenuButton(string name, Action<ContextMenu> populate)
    {
        if (this.FindControl<Button>(name) is not Button button) { return; }

        button.Click += (_, _) =>
        {
            if (button.ContextMenu == null) { return; }

            populate?.Invoke(button.ContextMenu);
            button.ContextMenu.Open(button);
        };
    }

    static void DetachCommands(ItemCollection items)
    {
        foreach (var item in items)
        {
            if (item is MenuItem menuItem)
            {
                menuItem.Command = null;
                DetachCommands(menuItem.Items);
            }
        }
    }

    void PopulateMenu(ContextMenu menu)
    {
        var installed = menu.Items.OfType<MenuItem>()
            .FirstOrDefault(m => m.Name == "PackMenu")?.Items.OfType<MenuItem>()
            .FirstOrDefault(m => m.Name == "InstalledPackagesMenu");
        if (installed == null) { return; }

        DetachCommands(installed.Items);
        installed.Items.Clear();

        foreach (var group in ApplicationModel.Instance.InstalledPackagesGroupedView)
        {
            var gameMenuItem = new MenuItem { Header = group.Name };

            foreach (var package in group.Items)
            {
                var packageMenuItem = new MenuItem
                {
                    Header = FormatPackageHeader(package),
                    Command = ApplicationModel.Instance.ActivatePackCommand,
                    CommandParameter = package,
                };

                var variants = package.AvailableVariants.ToList();
                if (variants.Count > 0)
                {
                    foreach (var variant in variants)
                    {
                        packageMenuItem.Items.Add(new MenuItem
                        {
                            Header = FormatVariantHeader(variant),
                            Command = ApplicationModel.Instance.ActivatePackCommand,
                            CommandParameter = variant,
                        });
                    }
                }

                gameMenuItem.Items.Add(packageMenuItem);
            }

            installed.Items.Add(gameMenuItem);
        }

        if (installed.Items.Count == 0)
        {
            installed.Items.Add(new MenuItem { Header = "No packs installed", IsEnabled = false });
        }
    }

    static object FormatPackageHeader(GamePack package)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, MaxWidth = 350 };
        panel.Children.Add(new TextBlock
        {
            Text = package.DisplayName,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 250,
        });

        if (!string.IsNullOrWhiteSpace(package.Author))
        {
            panel.Children.Add(new TextBlock
            {
                Text = package.Author,
                FontStyle = FontStyle.Italic,
                Margin = new Thickness(15, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = Brushes.Gray,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 80,
            });
        }

        if (ApplicationModel.Instance.ActiveGamePackage == package)
        {
            panel.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(3),
                BorderThickness = new Thickness(1),
                BorderBrush = Brushes.Gray,
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = "Active",
                    FontSize = 9,
                    Foreground = Brushes.Gray,
                    Margin = new Thickness(3, 1),
                },
            });
        }

        return panel;
    }

    static object FormatVariantHeader(PackVariant variant)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(new TextBlock
            { Text = variant.DisplayName, VerticalAlignment = VerticalAlignment.Center });

        if (ApplicationModel.Instance.ActiveGamePackageVariant == variant)
        {
            panel.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(3),
                BorderThickness = new Thickness(1),
                BorderBrush = Brushes.Gray,
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = "Active",
                    FontSize = 9,
                    Foreground = Brushes.Gray,
                    Margin = new Thickness(3, 1),
                },
            });
        }

        return panel;
    }

    static bool HasCmdModifier(KeyModifiers modifiers)
    {
        return modifiers.HasFlag(KeyModifiers.Control) || modifiers.HasFlag(KeyModifiers.Meta);
    }

    void MainWindow_PointerWheelChanged(object sender, PointerWheelEventArgs e)
    {
        if (HasCmdModifier(e.KeyModifiers))
        {
            var steps = (int)(e.Delta.Y * 3);
            ApplicationModel.Instance.IncrementMainLayoutScale(steps);
        }
    }

    public event EventHandler<KeyEventArgs> OnGlobalPreviewKeyDown;
    public event EventHandler<KeyEventArgs> OnGlobalPreviewKeyUp;

    void MainWindow_KeyDown(object sender, KeyEventArgs e)
    {
        if (ApplicationModel.Instance.IsPackageLoading)
        {
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F1)
        {
            if (ApplicationModel.Instance.OpenPackageDocumentationCommand.CanExecute(null))
            {
                ApplicationModel.Instance.OpenPackageDocumentationCommand.Execute(null);
            }

            e.Handled = true;
            return;
        }
        else if (e.Key == Key.F5)
        {
            ApplicationModel.Instance.RefreshCommand.Execute(null);
            e.Handled = true;
            return;
        }
        else if (e.Key == Key.F2)
        {
            ApplicationModel.Instance.ShowBroadcastViewCommand.Execute(null);
            e.Handled = true;
            return;
        }
        else if (e.Key == Key.F11)
        {
            var settings = ApplicationModel.Instance.PrimarySettings;
            if (settings != null)
            {
                settings.DisplayAllLocations = !settings.DisplayAllLocations;
            }
            else
            {
                ApplicationSettings.Instance.DisplayAllLocations = !ApplicationSettings.Instance.DisplayAllLocations;
            }

            e.Handled = true;
            return;
        }
        else if (e.Key == Key.F9)
        {
            SwitchOrientation();
            e.Handled = true;
            return;
        }
        else if (e.Key == Key.S)
        {
            if (HasCmdModifier(e.KeyModifiers) && e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            {
                ApplicationModel.Instance.SaveAsCommand.Execute(null);
                e.Handled = true;
                return;
            }
            else if (HasCmdModifier(e.KeyModifiers))
            {
                ApplicationModel.Instance.SaveCommand.Execute(null);
                e.Handled = true;
                return;
            }
        }
        else if (e.Key == Key.O && HasCmdModifier(e.KeyModifiers))
        {
            ApplicationModel.Instance.OpenCommand.Execute(null);
            e.Handled = true;
            return;
        }
        else if (e.Key == Key.D0 && HasCmdModifier(e.KeyModifiers))
        {
            ApplicationModel.Instance.ResetLayoutScale();
            e.Handled = true;
            return;
        }

        if (!e.Handled)
        {
            OnGlobalPreviewKeyDown?.Invoke(this, e);
        }
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        OnGlobalPreviewKeyUp?.Invoke(this, e);
        base.OnKeyUp(e);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (!_isRestoreClosing && WindowState != WindowState.Normal)
        {
            e.Cancel = true;
            _isRestoreClosing = true;
            ApplicationSettings.Instance.InitialMaximized =
                WindowState == WindowState.Maximized || WindowState == WindowState.FullScreen;
            WindowState = WindowState.Normal;
            Dispatcher.UIThread.Post(Close, DispatcherPriority.Background);
            return;
        }

        if (!_isRestoreClosing)
        {
            ApplicationSettings.Instance.InitialMaximized = false;
        }

        ApplicationSettings.Instance.InitialX = Position.X;
        ApplicationSettings.Instance.InitialY = Position.Y;
        ApplicationSettings.Instance.InitialWidth = double.IsFinite(Width) ? Width : Bounds.Width;
        ApplicationSettings.Instance.InitialHeight = double.IsFinite(Height) ? Height : Bounds.Height;

        if (ApplicationSettings.Instance.PromptOnRefreshClose)
        {
        }

        DeveloperTerminal?.Close();
        DeveloperTerminal = null;

        base.OnClosing(e);
    }

    void AllowResizePropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ApplicationModel.AllowResize)
            || e.PropertyName == nameof(ApplicationModel.PrimaryState))
        {
            UpdateResizeMode();
        }
    }

    void UpdateResizeMode()
    {
        var state = ApplicationModel.Instance.PrimaryState;
        var allow = state != null
            ? state.AllowResize
            : ApplicationModel.Instance.AllowResize;

        if (!allow)
        {
            CanResize = false;
            SizeToContent = SizeToContent.Manual;
            Dispatcher.UIThread.Post(() =>
            {
                var s2 = ApplicationModel.Instance.PrimaryState;
                var a2 = s2 != null
                    ? s2.AllowResize
                    : ApplicationModel.Instance.AllowResize;
                if (a2) { return; }

                // SizeToContent sizes the window on its own. An explicit
                // Width/Height survives it and takes effect once it is off.
                Width = double.NaN;
                Height = double.NaN;
                CanResize = false;
                SizeToContent = SizeToContent.WidthAndHeight;
                UpdateLayout();
            }, DispatcherPriority.Background);
        }
        else
        {
            CanResize = true;
            if (SizeToContent != SizeToContent.Manual)
            {
                if (Bounds.Width > 0 && Bounds.Height > 0)
                {
                    Width = Bounds.Width;
                    Height = Bounds.Height;
                }

                SizeToContent = SizeToContent.Manual;
            }
        }
    }

    void RefreshTrackerLayout()
    {
        var h = Bounds.Height > 0 ? Bounds.Height : Height;
        var w = Bounds.Width > 0 ? Bounds.Width : Width;
        var vertical = h > w;

        Layout layout = null;
        var layouts = ApplicationModel.Instance.PrimaryState?.Layouts;
        if (layouts != null)
        {
            layout = vertical
                ? layouts.FindLayout("tracker_vertical") ?? layouts.FindLayout("tracker_default")
                : layouts.FindLayout("tracker_horizontal") ?? layouts.FindLayout("tracker_default");
        }

        ShowLayout(layout, vertical ? "-> vertical" : "-> horizontal");
    }

    void SwitchOrientationMenuItem_Click(object sender, RoutedEventArgs e)
    {
        SwitchOrientation();
    }

    void SwitchOrientation()
    {
        var width = double.IsFinite(Width) && Width > 0 ? Width : Bounds.Width;
        var height = double.IsFinite(Height) && Height > 0 ? Height : Bounds.Height;
        if (width <= 0 || height <= 0) { return; }

        (Width, Height) = (height, width);
    }

    readonly Dictionary<Layout, LayoutControl> _layoutViews =
        [];

    LayoutControl TrackerLayout { get; set; }

    void ShowLayout(Layout layout, string reason)
    {
        if (TrackerLayoutHost == null) { return; }

        if (layout == null)
        {
            foreach (var existing in _layoutViews.Values)
            {
                existing.IsVisible = false;
            }

            TrackerLayout = null;
            return;
        }

        if (ReferenceEquals(TrackerLayout?.DataContext, layout)) { return; }

        if (!_layoutViews.TryGetValue(layout, out var view))
        {
            view = new LayoutControl { IsVisible = false };
            _layoutViews[layout] = view;
            TrackerLayoutHost.Children.Add(view);
            LayoutRebuildDiagnostics.MeasureFirstBuild(view, layout, reason);
        }

        foreach (var kv in _layoutViews)
        {
            kv.Value.IsVisible = ReferenceEquals(kv.Key, layout);
        }

        TrackerLayout = view;

        SchedulePrewarm(layout);
    }

    bool _prewarmScheduled;

    void SchedulePrewarm(Layout active)
    {
        if (_prewarmScheduled) { return; }

        _prewarmScheduled = true;
        Dispatcher.UIThread.Post(
            () => PrewarmInactiveLayout(active),
            DispatcherPriority.Background);
    }

    void PrewarmInactiveLayout(Layout active)
    {
        var layouts = ApplicationModel.Instance.PrimaryState?.Layouts;
        if (layouts == null || TrackerLayoutHost == null) { return; }

        var other = layouts.FindLayout("tracker_vertical");
        if (other == null || ReferenceEquals(other, active))
        {
            other = layouts.FindLayout("tracker_horizontal");
        }

        if (other == null || ReferenceEquals(other, active)) { return; }

        if (_layoutViews.ContainsKey(other)) { return; }

        var view = new LayoutControl();
        _layoutViews[other] = view;
        TrackerLayoutHost.Children.Add(view);
        view.DataContext = other;

        view.Measure(new Size(Bounds.Height, Bounds.Width));
        view.Arrange(new Rect(0, 0, Bounds.Height, Bounds.Width));
        view.IsVisible = false;
    }

    void ResetLayoutViews()
    {
        foreach (var view in _layoutViews.Values)
        {
            view.DataContext = null;
            TrackerLayoutHost?.Children.Remove(view);
        }

        _layoutViews.Clear();
        TrackerLayout = null;
        _prewarmScheduled = false;
    }

    TrackerState _activeStateForResize;
    TrackerState _stateBackingLayoutViews;

    void OnPrimaryStateChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ApplicationModel.PrimaryState)) { return; }

        var newState = ApplicationModel.Instance.PrimaryState;
        if (ReferenceEquals(newState, _stateBackingLayoutViews)) { return; }

        _stateBackingLayoutViews = newState;
        ResetLayoutViews();
        RefreshTrackerLayout();
        RebindActiveStateAllowResize();
        UpdateResizeMode();
    }

    void RebindActiveStateAllowResize()
    {
        var newState = ApplicationModel.Instance.PrimaryState;
        if (ReferenceEquals(newState, _activeStateForResize)) { return; }

        _activeStateForResize?.PropertyChanged -= OnActiveStateAllowResizeChanged;

        _activeStateForResize = newState;
        _activeStateForResize?.PropertyChanged += OnActiveStateAllowResizeChanged;
    }

    void OnActiveStateAllowResizeChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TrackerState.AllowResize))
        {
            // The tracker state raises this on the tracker thread.
            Dispatcher.UIThread.Post(UpdateResizeMode);
        }
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        var oldAspect = e.PreviousSize.Height > e.PreviousSize.Width;
        var newAspect = e.NewSize.Height > e.NewSize.Width;

        if (oldAspect != newAspect)
        {
            RefreshTrackerLayout();
        }

        base.OnSizeChanged(e);
    }

    public DeveloperTerminal DeveloperTerminal { get; private set; }

    public void ShowDeveloperTerminal()
    {
        if (DeveloperTerminal == null)
        {
            DeveloperTerminal = new DeveloperTerminal();
            DeveloperTerminal.Closing += (_, _) => DeveloperTerminal = null;
            Dispatcher.UIThread.Post(() => DeveloperTerminal.Show());
        }
        else
        {
            DeveloperTerminal.Activate();
        }
    }

    public BroadcastView BroadcastView { get; private set; }

    public void ShowBroadcastView()
    {
        if (BroadcastView == null)
        {
            BroadcastView = new BroadcastView();
            BroadcastView.Closing += (_, _) => BroadcastView = null;
            BroadcastView.Show();
        }
        else
        {
            BroadcastView.Activate();
        }
    }

    void CloseBroadcastView()
    {
        if (BroadcastView != null)
        {
            try { BroadcastView.Close(); }
            catch { }

            BroadcastView = null;
        }
    }
}
