using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using EmoTracker.Data;
using EmoTracker.Data.Layout;
using EmoTracker.Data.Scripting;
using System;
using System.ComponentModel;
using System.Linq;
using EmoTracker.Data.Packages;

namespace EmoTracker
{
    public partial class MainWindow : Window
    {
        private bool mIsRestoreClosing = false;

        public MainWindow()
        {
            InitializeComponent();

            ApplicationModel.Instance.Initialize();
            ApplicationModel.Instance.MainWindow = this;
            DataContext = ApplicationModel.Instance;
            ApplicationModel.Instance.PropertyChanged += AllowResizePropertyChanged;
            ApplicationModel.Instance.PropertyChanged += OnPrimaryStateChanged;

            EmoTracker.Data.Sessions.PackageLoader.OnPackageLoadComplete += OnAnyPackageLoadComplete;
            EmoTracker.UI.UiStallMonitor.Start();
            mStateBackingLayoutViews = ApplicationModel.Instance.PrimaryState;
            RebindActiveStateAllowResize();

            if (ApplicationSettings.Instance.InitialWidth >= 0.0)
                Width = ApplicationSettings.Instance.InitialWidth;
            if (ApplicationSettings.Instance.InitialHeight >= 0.0)
                Height = ApplicationSettings.Instance.InitialHeight;

            if (!double.IsNaN(ApplicationSettings.Instance.InitialX) &&
                !double.IsNaN(ApplicationSettings.Instance.InitialY))
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Position = new PixelPoint(
                    (int)ApplicationSettings.Instance.InitialX,
                    (int)ApplicationSettings.Instance.InitialY);
            }

            this.Loaded += MainWindow_Loaded;
            this.AddHandler(KeyDownEvent, MainWindow_KeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            this.PointerWheelChanged += MainWindow_PointerWheelChanged;

            this.Closed += (_, __) =>
            {
                ApplicationModel.Instance.PropertyChanged -= OnPrimaryStateChanged;
                CloseBroadcastView();
            };

            RefreshTrackerLayout();
            UpdateResizeMode();
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            Loaded -= MainWindow_Loaded;
            EnsureWindowIsOnScreen();

            if (ApplicationSettings.Instance.InitialMaximized)
                WindowState = WindowState.Maximized;

            WireMenuButton("SettingsButton", PopulateMenu);

            var (_, message) = await ApplicationModel.Instance.LoadDefaultPackageAsync();
            if (!string.IsNullOrWhiteSpace(message))
                ApplicationModel.Instance.PushMarkdownNotification(NotificationType.Error, message);

            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                TrackerLayout?.Focus();
            });
        }

        private void EnsureWindowIsOnScreen()
        {
            var screens = Screens;
            if (screens == null || screens.ScreenCount == 0)
                return;

            var pos = Position;
            bool onAnyScreen = false;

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

        private void WireMenuButton(string name, Action<ContextMenu> populate)
        {
            if (this.FindControl<Button>(name) is not Button button)
                return;

            button.Click += (_, _) =>
            {
                if (button.ContextMenu == null)
                    return;

                populate?.Invoke(button.ContextMenu);
                button.ContextMenu.Open(button);
            };
        }

        private static void DetachCommands(ItemCollection items)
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

        private void PopulateMenu(ContextMenu menu)
        {
            var installed = menu.Items.OfType<MenuItem>()
                .FirstOrDefault(m => m.Name == "PackMenu")?.Items.OfType<MenuItem>()
                .FirstOrDefault(m => m.Name == "InstalledPackagesMenu");
            if (installed == null)
                return;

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

                    var variants = package.AvailableVariants?.ToList();
                    if (variants != null && variants.Count > 0)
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
                installed.Items.Add(new MenuItem { Header = "No packs installed", IsEnabled = false });
        }

        private static object FormatPackageHeader(GamePack package)
        {
            var panel = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, MaxWidth = 350 };
            panel.Children.Add(new Avalonia.Controls.TextBlock
            {
                Text = package.DisplayName,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis,
                MaxWidth = 250,
            });

            if (!string.IsNullOrWhiteSpace(package.Author))
            {
                panel.Children.Add(new Avalonia.Controls.TextBlock
                {
                    Text = package.Author,
                    FontStyle = Avalonia.Media.FontStyle.Italic,
                    Margin = new Thickness(15, 0, 0, 0),
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                    Foreground = Avalonia.Media.Brushes.Gray,
                    TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis,
                    MaxWidth = 80,
                });
            }

            if (ApplicationModel.Instance.ActiveGamePackage == package)
            {
                panel.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(3),
                    BorderThickness = new Thickness(1),
                    BorderBrush = Avalonia.Media.Brushes.Gray,
                    Margin = new Thickness(10, 0, 0, 0),
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                    Child = new Avalonia.Controls.TextBlock
                    {
                        Text = "Active",
                        FontSize = 9,
                        Foreground = Avalonia.Media.Brushes.Gray,
                        Margin = new Thickness(3, 1),
                    },
                });
            }

            return panel;
        }

        private static object FormatVariantHeader(PackVariant variant)
        {
            var panel = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal };
            panel.Children.Add(new Avalonia.Controls.TextBlock { Text = variant.DisplayName, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });

            if (ApplicationModel.Instance.ActiveGamePackageVariant == variant)
            {
                panel.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(3),
                    BorderThickness = new Thickness(1),
                    BorderBrush = Avalonia.Media.Brushes.Gray,
                    Margin = new Thickness(10, 0, 0, 0),
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                    Child = new Avalonia.Controls.TextBlock
                    {
                        Text = "Active",
                        FontSize = 9,
                        Foreground = Avalonia.Media.Brushes.Gray,
                        Margin = new Thickness(3, 1),
                    },
                });
            }

            return panel;
        }

        private static bool HasCmdModifier(KeyModifiers modifiers)
        {
            return modifiers.HasFlag(KeyModifiers.Control) || modifiers.HasFlag(KeyModifiers.Meta);
        }

        private void MainWindow_PointerWheelChanged(object sender, PointerWheelEventArgs e)
        {
            if (HasCmdModifier(e.KeyModifiers))
            {
                int steps = (int)(e.Delta.Y * 3);
                ApplicationModel.Instance.IncrementMainLayoutScale(steps);
            }
        }

        public event EventHandler<KeyEventArgs> OnGlobalPreviewKeyDown;
        public event EventHandler<KeyEventArgs> OnGlobalPreviewKeyUp;

        private void MainWindow_KeyDown(object sender, KeyEventArgs e)
        {
            if (ApplicationModel.Instance.IsPackageLoading)
            {
                e.Handled = true;
                return;
            }

            if (e.Key == Key.F1)
            {
                if (ApplicationModel.Instance.OpenPackageDocumentationCommand.CanExecute(null))
                    ApplicationModel.Instance.OpenPackageDocumentationCommand.Execute(null);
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
                UI.SettingsCopy settings = ApplicationModel.Instance.PrimarySettings;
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
                OnGlobalPreviewKeyDown?.Invoke(this, e);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            OnGlobalPreviewKeyUp?.Invoke(this, e);
            base.OnKeyUp(e);
        }

        protected override void OnClosing(WindowClosingEventArgs e)
        {
            if (!mIsRestoreClosing && WindowState != WindowState.Normal)
            {
                e.Cancel = true;
                mIsRestoreClosing = true;
                ApplicationSettings.Instance.InitialMaximized =
                    WindowState == WindowState.Maximized || WindowState == WindowState.FullScreen;
                WindowState = WindowState.Normal;
                Avalonia.Threading.Dispatcher.UIThread.Post(Close, Avalonia.Threading.DispatcherPriority.Background);
                return;
            }

            if (!mIsRestoreClosing)
                ApplicationSettings.Instance.InitialMaximized = false;
            ApplicationSettings.Instance.InitialX = Position.X;
            ApplicationSettings.Instance.InitialY = Position.Y;
            ApplicationSettings.Instance.InitialWidth = double.IsFinite(Width) ? Width : Bounds.Width;
            ApplicationSettings.Instance.InitialHeight = double.IsFinite(Height) ? Height : Bounds.Height;

            if (ApplicationSettings.Instance.PromptOnRefreshClose)
            {
            }

            if (DeveloperTerminal != null)
            {
                DeveloperTerminal.Close();
                DeveloperTerminal = null;
            }

            base.OnClosing(e);
        }

        private void AllowResizePropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ApplicationModel.AllowResize)
                || e.PropertyName == nameof(ApplicationModel.PrimaryState))
                UpdateResizeMode();
        }

        private void UpdateResizeMode()
        {
            var state = ApplicationModel.Instance.PrimaryState;
            bool allow = state != null
                ? state.AllowResize
                : ApplicationModel.Instance.AllowResize;

            if (!allow)
            {
                CanResize = false;
                SizeToContent = SizeToContent.Manual;
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    var s2 = ApplicationModel.Instance.PrimaryState;
                    bool a2 = s2 != null
                        ? s2.AllowResize
                        : ApplicationModel.Instance.AllowResize;
                    if (a2) return;

                    // SizeToContent sizes the window on its own. An explicit
                    // Width/Height survives it and takes effect once it is off.
                    Width = double.NaN;
                    Height = double.NaN;
                    CanResize = false;
                    SizeToContent = SizeToContent.WidthAndHeight;
                    UpdateLayout();
                }, Avalonia.Threading.DispatcherPriority.Background);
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

        private void RefreshTrackerLayout()
        {
            double h = Bounds.Height > 0 ? Bounds.Height : Height;
            double w = Bounds.Width > 0 ? Bounds.Width : Width;
            bool vertical = h > w;

            EmoTracker.Data.Layout.Layout layout = null;
            var layouts = ApplicationModel.Instance.PrimaryState?.Layouts;
            if (layouts != null)
            {
                layout = vertical
                    ? layouts.FindLayout("tracker_vertical") ?? layouts.FindLayout("tracker_default")
                    : layouts.FindLayout("tracker_horizontal") ?? layouts.FindLayout("tracker_default");
            }
            if (layout == null)
            {
                layout = vertical
                    ? ApplicationModel.Instance.TrackerVerticalLayout
                    : ApplicationModel.Instance.TrackerHorizontalLayout;
            }
            ShowLayout(layout, vertical ? "-> vertical" : "-> horizontal");
        }

        private void SwitchOrientationMenuItem_Click(object sender, RoutedEventArgs e)
        {
            SwitchOrientation();
        }

        private void SwitchOrientation()
        {
            double width = double.IsFinite(Width) && Width > 0 ? Width : Bounds.Width;
            double height = double.IsFinite(Height) && Height > 0 ? Height : Bounds.Height;
            if (width <= 0 || height <= 0)
                return;

            (Width, Height) = (height, width);
        }

        readonly System.Collections.Generic.Dictionary<EmoTracker.Data.Layout.Layout, UI.LayoutControl> mLayoutViews =
            new System.Collections.Generic.Dictionary<EmoTracker.Data.Layout.Layout, UI.LayoutControl>();

        UI.LayoutControl TrackerLayout { get; set; }

        void ShowLayout(EmoTracker.Data.Layout.Layout layout, string reason)
        {
            if (TrackerLayoutHost == null) return;
            if (layout == null)
            {
                foreach (var existing in mLayoutViews.Values)
                    existing.IsVisible = false;
                TrackerLayout = null;
                return;
            }
            if (ReferenceEquals(TrackerLayout?.DataContext, layout))
                return;

            if (!mLayoutViews.TryGetValue(layout, out UI.LayoutControl view))
            {
                view = new UI.LayoutControl { IsVisible = false };
                mLayoutViews[layout] = view;
                TrackerLayoutHost.Children.Add(view);
                UI.LayoutRebuildDiagnostics.MeasureFirstBuild(view, layout, reason);
            }

            foreach (var kv in mLayoutViews)
                kv.Value.IsVisible = ReferenceEquals(kv.Key, layout);
            TrackerLayout = view;

            SchedulePrewarm(layout);
        }

        bool mPrewarmScheduled;

        void SchedulePrewarm(EmoTracker.Data.Layout.Layout active)
        {
            if (mPrewarmScheduled) return;
            mPrewarmScheduled = true;
            Avalonia.Threading.Dispatcher.UIThread.Post(
                () => PrewarmInactiveLayout(active),
                Avalonia.Threading.DispatcherPriority.Background);
        }

        void PrewarmInactiveLayout(EmoTracker.Data.Layout.Layout active)
        {
            var layouts = ApplicationModel.Instance.PrimaryState?.Layouts;
            if (layouts == null || TrackerLayoutHost == null) return;

            var other = layouts.FindLayout("tracker_vertical");
            if (other == null || ReferenceEquals(other, active))
                other = layouts.FindLayout("tracker_horizontal");
            if (other == null || ReferenceEquals(other, active)) return;
            if (mLayoutViews.ContainsKey(other)) return;

            var view = new UI.LayoutControl();
            mLayoutViews[other] = view;
            TrackerLayoutHost.Children.Add(view);
            view.DataContext = other;

            view.Measure(new Size(Bounds.Height, Bounds.Width));
            view.Arrange(new Rect(0, 0, Bounds.Height, Bounds.Width));
            view.IsVisible = false;
        }

        void ResetLayoutViews()
        {
            foreach (var view in mLayoutViews.Values)
            {
                view.DataContext = null;
                TrackerLayoutHost?.Children.Remove(view);
            }
            mLayoutViews.Clear();
            TrackerLayout = null;
            mPrewarmScheduled = false;
        }

        private EmoTracker.Data.Sessions.TrackerState mActiveStateForResize;
        private EmoTracker.Data.Sessions.TrackerState mStateBackingLayoutViews;

        private void OnPrimaryStateChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(ApplicationModel.PrimaryState)) return;

            var newState = ApplicationModel.Instance.PrimaryState;
            if (ReferenceEquals(newState, mStateBackingLayoutViews)) return;

            mStateBackingLayoutViews = newState;
            ResetLayoutViews();
            RefreshTrackerLayout();
            RebindActiveStateAllowResize();
            UpdateResizeMode();
        }

        private void RebindActiveStateAllowResize()
        {
            var newState = ApplicationModel.Instance.PrimaryState;
            if (ReferenceEquals(newState, mActiveStateForResize)) return;
            if (mActiveStateForResize != null)
                mActiveStateForResize.PropertyChanged -= OnActiveStateAllowResizeChanged;
            mActiveStateForResize = newState;
            if (mActiveStateForResize != null)
                mActiveStateForResize.PropertyChanged += OnActiveStateAllowResizeChanged;
        }

        private void OnActiveStateAllowResizeChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(EmoTracker.Data.Sessions.TrackerState.AllowResize))
            {
                // The tracker state raises this on the tracker thread.
                Avalonia.Threading.Dispatcher.UIThread.Post(UpdateResizeMode);
            }
        }

        private void OnAnyPackageLoadComplete(object sender, EmoTracker.Data.Sessions.PackageLoader.PackageLoadEventArgs e)
        {
            if (e?.Target != null && ReferenceEquals(e.Target, ApplicationModel.Instance.PrimaryState))
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    if (!e.IsCandidateActivation)
                    {
                        ResetLayoutViews();
                        RefreshTrackerLayout();
                        UpdateResizeMode();
                    }
                    ApplicationModel.Instance.RefreshBroadcastLayout();
                });
            }
        }

        protected override void OnSizeChanged(SizeChangedEventArgs e)
        {
            bool bOldAspect = e.PreviousSize.Height > e.PreviousSize.Width;
            bool bNewAspect = e.NewSize.Height > e.NewSize.Width;

            if (bOldAspect != bNewAspect)
                RefreshTrackerLayout();

            base.OnSizeChanged(e);
        }

        public UI.DeveloperTerminal DeveloperTerminal { get; private set; }

        public void ShowDeveloperTerminal()
        {
            if (DeveloperTerminal == null)
            {
                DeveloperTerminal = new UI.DeveloperTerminal();
                DeveloperTerminal.Closing += (_, _) => DeveloperTerminal = null;
                Avalonia.Threading.Dispatcher.UIThread.Post(() => DeveloperTerminal.Show());
            }
            else
            {
                DeveloperTerminal.Activate();
            }
        }

        private UI.BroadcastView mBroadcastView;

        public UI.BroadcastView BroadcastView => mBroadcastView;

        public void ShowBroadcastView()
        {
            if (mBroadcastView == null)
            {
                mBroadcastView = new UI.BroadcastView();
                mBroadcastView.Closing += (_, _) => mBroadcastView = null;
                mBroadcastView.Show();
            }
            else
            {
                mBroadcastView.Activate();
            }
        }

        void CloseBroadcastView()
        {
            if (mBroadcastView != null)
            {
                try { mBroadcastView.Close(); } catch { }
                mBroadcastView = null;
            }
        }

    }
}
