using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using EmoTracker.Data;
using EmoTracker.Data.Layout;
using EmoTracker.Services.Updates;
using System;
using System.ComponentModel;
using System.Linq;

namespace EmoTracker
{
    public partial class MainWindow : Window
    {
        // Set to true when we cancel a close, restore the window, then re-close
        // so we can capture the accurate normal-state bounds before saving.
        private bool mIsRestoreClosing = false;

        public WindowContext WindowContext { get; }

        public MainWindow()
        {
            WindowContext = new WindowContext("primary") { OwnerWindow = this };

            InitializeComponent();

            ApplicationModel.Instance.Initialize();
            DataContext = ApplicationModel.Instance;
            ApplicationModel.Instance.PropertyChanged += Instance_PropertyChanged;
            ApplicationModel.Instance.PropertyChanged += AllowResizePropertyChanged;

            ApplicationModel.Instance.RegisterWindow(WindowContext);
            WindowContext.ActiveState = ApplicationModel.Instance.PrimaryState;
            ApplicationModel.Instance.CurrentlyActiveWindowContext = WindowContext;
            this.Activated += (_, __) => ApplicationModel.Instance.CurrentlyActiveWindowContext = WindowContext;
            this.Closed += (_, __) => ApplicationModel.Instance.UnregisterWindow(WindowContext);

            // Phase 7 XAML migration: drive per-window layout refresh from
            // this window's WindowContext.ActiveState changes (rather than
            // the previously-used global ApplicationModel.TrackerLayout
            // slot, which couldn't differentiate between multiple windows).
            WindowContext.PropertyChanged += OnWindowContextPropertyChanged;
            EmoTracker.Data.Sessions.PackageLoader.OnPackageLoadComplete += OnAnyPackageLoadComplete;
            // Hook the seeded ActiveState's AllowResize-change notification
            // up front; OnWindowContextPropertyChanged rebinds it whenever
            // the active tab switches.
            RebindActiveStateAllowResize();

            if (ApplicationSettings.Instance.InitialWidth >= 0.0)
                Width = ApplicationSettings.Instance.InitialWidth;
            if (ApplicationSettings.Instance.InitialHeight >= 0.0)
                Height = ApplicationSettings.Instance.InitialHeight;

            // Restore window position if previously saved
            if (!double.IsNaN(ApplicationSettings.Instance.InitialX) &&
                !double.IsNaN(ApplicationSettings.Instance.InitialY))
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Position = new PixelPoint(
                    (int)ApplicationSettings.Instance.InitialX,
                    (int)ApplicationSettings.Instance.InitialY);
            }

            this.Loaded += MainWindow_Loaded;
            // Use Tunnel routing to match WPF's PreviewKeyDown — the window
            // handles shortcuts before any child control can consume the key.
            this.AddHandler(KeyDownEvent, MainWindow_KeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            this.PointerWheelChanged += MainWindow_PointerWheelChanged;

            // Per-window broadcast lifecycle. Each MainWindow owns its own
            // visible BroadcastView (lazy, opened via menu / F2) and its
            // own off-screen HiddenBroadcastWindow (auto-managed based on
            // settings + the host's active broadcast layout). Both bind to
            // this window's WindowContext.BroadcastLayout, so each
            // window's broadcast feed follows its own active tab.
            WindowContext.PropertyChanged += OnWindowContextBroadcastChanged;
            ApplicationSettings.Instance.PropertyChanged += OnAppSettingsBroadcastChanged;
            this.Closed += (_, __) =>
            {
                WindowContext.PropertyChanged -= OnWindowContextBroadcastChanged;
                ApplicationSettings.Instance.PropertyChanged -= OnAppSettingsBroadcastChanged;
                CloseBroadcastView();
                DestroyHiddenBroadcast();
            };
            ReconcileHiddenBroadcast();

            // Set initial layout and resize mode
            RefreshTrackerLayout();
            UpdateResizeMode();
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // Validate restored position is still on a visible screen
            EnsureWindowIsOnScreen();

            // Restore maximized state after position/size are set so the
            // normal-state bounds are established first
            if (ApplicationSettings.Instance.InitialMaximized)
                WindowState = WindowState.Maximized;

            if (this.FindControl<Button>("SettingsButton") is Button settingsBtn)
                settingsBtn.Click += SettingsButton_Click;

            if (this.FindControl<MenuItem>("CheckForUpdatesMenuItem") is MenuItem checkUpdatesItem)
                checkUpdatesItem.Click += CheckForUpdatesMenuItem_Click;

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
                // Check that at least part of the title bar (top-left corner + some margin) is visible
                if (pos.X + 50 > bounds.X && pos.X < bounds.X + bounds.Width &&
                    pos.Y >= bounds.Y && pos.Y < bounds.Y + bounds.Height)
                {
                    onAnyScreen = true;
                    break;
                }
            }

            if (!onAnyScreen)
            {
                // Reset to center of primary screen
                WindowStartupLocation = WindowStartupLocation.CenterScreen;
                var primary = screens.Primary ?? screens.All[0];
                var wa = primary.WorkingArea;
                var scaling = primary.Scaling;
                Position = new PixelPoint(
                    wa.X + (int)((wa.Width - Width * scaling) / 2),
                    wa.Y + (int)((wa.Height - Height * scaling) / 2));
            }
        }

        private async void CheckForUpdatesMenuItem_Click(object sender, RoutedEventArgs e)
        {
            await UpdateService.Instance.CheckAndShowUpdateWindowAsync();
        }

        private void SettingsButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.ContextMenu != null)
            {
                PopulateInstalledPackagesMenu();
                btn.ContextMenu.Open(btn);
            }
        }

        private void PopulateInstalledPackagesMenu()
        {
            if (this.FindControl<Button>("SettingsButton")?.ContextMenu is not ContextMenu menu)
                return;

            var installedMenu = menu.Items.OfType<MenuItem>()
                .FirstOrDefault(m => m.Name == "InstalledPackagesMenu");
            if (installedMenu == null)
                return;

            // Unsubscribe old items from command events before clearing.
            // MenuItem internally subscribes to ICommand.CanExecuteChanged when
            // Command is assigned. Clearing the collection leaves orphaned
            // subscriptions alive on the singleton ActivatePackCommand.
            foreach (var item in installedMenu.Items)
            {
                if (item is MenuItem outerMi)
                {
                    outerMi.Command = null;
                    foreach (var sub in outerMi.Items)
                    {
                        if (sub is MenuItem innerMi)
                            innerMi.Command = null;
                    }
                }
            }
            installedMenu.Items.Clear();

            var groups = ApplicationModel.Instance.InstalledPackagesGroupedView;
            foreach (var group in groups)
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

                    // Add variant sub-items
                    var variants = package.AvailableVariants?.ToList();
                    if (variants != null && variants.Count > 0)
                    {
                        foreach (var variant in variants)
                        {
                            var variantMenuItem = new MenuItem
                            {
                                Header = FormatVariantHeader(variant),
                                Command = ApplicationModel.Instance.ActivatePackCommand,
                                CommandParameter = variant,
                            };
                            packageMenuItem.Items.Add(variantMenuItem);
                        }
                    }

                    gameMenuItem.Items.Add(packageMenuItem);
                }

                installedMenu.Items.Add(gameMenuItem);
            }
        }

        private static object FormatPackageHeader(IGamePackage package)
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

        private static object FormatVariantHeader(IGamePackageVariant variant)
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

        /// <summary>
        /// Check for the platform command modifier: Meta (Cmd) on macOS, Control on Windows/Linux.
        /// </summary>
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
                ApplicationSettings.Instance.DisplayAllLocations = !ApplicationSettings.Instance.DisplayAllLocations;
                e.Handled = true;
                return;
            }
            else if (e.Key == Key.F10 && UI.LayoutRebuildDiagnostics.Enabled)
            {
                // Diagnostics: discard the current orientation's view and rebuild it,
                // so the tree build can be profiled on its own. A normal flip is now
                // a visibility toggle and measures nothing.
                ForceRebuildCurrentLayout();
                e.Handled = true;
                return;
            }
            else if (e.Key == Key.F9 && UI.LayoutRebuildDiagnostics.Enabled)
            {
                // Diagnostics: flip the aspect ratio in one step. Dragging the
                // window emits a stream of resize events that keeps the UI
                // thread busy well past the swap, which contaminates any
                // measurement of it.
                (Width, Height) = (Height, Width);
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
            // If closing while maximized or fullscreen, cancel this close, restore the window
            // to normal so the OS reports accurate bounds, then re-close on the next frame.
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

            // Save window state, position, and size for next launch.
            // At this point WindowState is Normal (either it was already, or we just restored it above).
            if (!mIsRestoreClosing)
                ApplicationSettings.Instance.InitialMaximized = false;
            ApplicationSettings.Instance.InitialX = Position.X;
            ApplicationSettings.Instance.InitialY = Position.Y;
            ApplicationSettings.Instance.InitialWidth = Width;
            ApplicationSettings.Instance.InitialHeight = Height;

            if (ApplicationSettings.Instance.PromptOnRefreshClose)
            {
                // For Phase 6 just close — async dialog in Phase 7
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
            var state = WindowContext?.ActiveState;
            bool allow = state != null
                ? state.AllowResize
                : ApplicationModel.Instance.AllowResize;

            if (!allow)
            {
                CanResize = false;
                // Release any current SizeToContent so the dispatcher
                // tick below re-engages it as a fresh assignment that
                // Avalonia treats as an invalidation worth measuring.
                SizeToContent = SizeToContent.Manual;
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    var s2 = WindowContext?.ActiveState;
                    bool a2 = s2 != null
                        ? s2.AllowResize
                        : ApplicationModel.Instance.AllowResize;
                    if (a2) return;

                    // Clear any pinned Width/Height so the unconstrained measure below
                    // gets the true natural size of the fixed-size pack's layout.
                    Width = double.NaN;
                    Height = double.NaN;
                    CanResize = false;

                    // Avalonia's SizeToContent.WidthAndHeight measures with the current
                    // Bounds as available size (not infinity), so locked-down content
                    // reports a clipped DesiredSize. Drive an unconstrained measure
                    // ourselves, then pin Width/Height before re-engaging WidthAndHeight.
                    InvalidateMeasure();
                    Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    var nat = ((Avalonia.Layout.Layoutable)this).DesiredSize;

                    if (nat.Width > 0 && nat.Height > 0
                        && !double.IsInfinity(nat.Width) && !double.IsInfinity(nat.Height))
                    {
                        Width = nat.Width;
                        Height = nat.Height;
                    }
                    SizeToContent = SizeToContent.WidthAndHeight;
                    UpdateLayout();
                }, Avalonia.Threading.DispatcherPriority.Background);
            }
            else
            {
                CanResize = true;
                SizeToContent = SizeToContent.Manual;
            }
        }

        private void Instance_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            RefreshTrackerLayout();
        }

        private void RefreshTrackerLayout()
        {
            double h = Bounds.Height > 0 ? Bounds.Height : Height;
            double w = Bounds.Width > 0 ? Bounds.Width : Width;
            bool vertical = h > w;

            EmoTracker.Data.Layout.Layout layout = null;
            var layouts = WindowContext?.ActiveState?.Layouts;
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

        // One LayoutControl per Layout, built on first use and kept. Switching
        // orientation then costs a visibility toggle instead of tearing down and
        // rebuilding ~620 visuals to change ~16 of them.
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

        void ForceRebuildCurrentLayout()
        {
            var layout = TrackerLayout?.DataContext as EmoTracker.Data.Layout.Layout;
            if (layout == null || TrackerLayoutHost == null) return;

            if (mLayoutViews.TryGetValue(layout, out UI.LayoutControl old))
            {
                old.DataContext = null;
                TrackerLayoutHost.Children.Remove(old);
                mLayoutViews.Remove(layout);
            }
            TrackerLayout = null;
            ShowLayout(layout, "FORCED REBUILD");
        }

        bool mPrewarmScheduled;

        // The first flip to an orientation pays the full tree build. Do it while
        // the pack is still settling instead, at Background priority so it lands
        // after the visible layout has been shown.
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
            var layouts = WindowContext?.ActiveState?.Layouts;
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

            // Avalonia realizes ContentPresenter children during measure, and skips
            // measure entirely for an invisible subtree — so the tree only actually
            // gets built if we measure it while visible. Swap the extents: this is
            // the layout for the other aspect.
            view.Measure(new Size(Bounds.Height, Bounds.Width));
            view.Arrange(new Rect(0, 0, Bounds.Height, Bounds.Width));
            view.IsVisible = false;
        }

        // A pack reload replaces every Layout instance, so the cached views are
        // dead weight bound to objects nothing else references any more.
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

        private void OnWindowContextPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(WindowContext.ActiveState))
            {
                ResetLayoutViews();
                RefreshTrackerLayout();
                RebindActiveStateAllowResize();
                UpdateResizeMode();
            }
        }

        private void RebindActiveStateAllowResize()
        {
            var newState = WindowContext?.ActiveState;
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
                UpdateResizeMode();
        }

        // When any pack-load completes, if this window's active state was
        // the load target, refresh layout (its Layouts are now populated)
        // and snap the resize mode + size to the freshly-loaded pack's
        // AllowResize. Without the resize update here, opening a fixed-
        // size pack into the active tab would render the layout but
        // leave the window at its previous (resizable) bounds.
        private void OnAnyPackageLoadComplete(object sender, EmoTracker.Data.Sessions.PackageLoader.PackageLoadEventArgs e)
        {
            if (e?.Target != null && ReferenceEquals(e.Target, WindowContext?.ActiveState))
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    ResetLayoutViews();
                    RefreshTrackerLayout();
                    UpdateResizeMode();
                    // Notify BroadcastLayout subscribers (HiddenBroadcastWindow,
                    // BroadcastView, ReconcileHiddenBroadcast) that the layout
                    // instance was replaced by the reload. ActiveState didn't
                    // change so the normal ActiveState-setter notification never
                    // fires — this explicit call is the only trigger.
                    WindowContext?.RefreshBroadcastLayout();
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

        // =================================================================
        //  Per-window broadcast (visible BroadcastView + hidden NDI window)
        // =================================================================
        //
        // Each MainWindow owns its own pair of broadcast windows so that
        // the user can have multiple tracker windows broadcasting their
        // own active-tab content simultaneously. Both windows bind to
        // this window's WindowContext.BroadcastLayout, so switching tabs
        // in this window automatically updates this window's broadcast
        // feed without affecting any other window's feed.

        private UI.BroadcastView mBroadcastView;
        private Extensions.NDI.HiddenBroadcastWindow mHiddenBroadcast;

        /// <summary>
        /// The visible broadcast window for THIS app window, or null if
        /// the user hasn't opened it. Exposed so the screenshot tooling
        /// and similar can find a per-window broadcast view.
        /// </summary>
        public UI.BroadcastView BroadcastView => mBroadcastView;

        /// <summary>
        /// Lazy-creates and shows this window's <see cref="UI.BroadcastView"/>
        /// (or activates an existing one). The view binds to this window's
        /// <see cref="WindowContext.BroadcastLayout"/> and follows the
        /// active tab in this window.
        /// </summary>
        public void ShowBroadcastView()
        {
            if (mBroadcastView == null)
            {
                mBroadcastView = new UI.BroadcastView(WindowContext);
                mBroadcastView.Closing += (_, _) => mBroadcastView = null;
                // No owner so the broadcast view is an independent
                // top-level window — passing this as owner forces the OS
                // to keep the broadcast view above the host window at
                // all times, which the user almost never wants.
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
                try { mBroadcastView.Close(); } catch { /* defensive */ }
                mBroadcastView = null;
            }
        }

        // -- Hidden broadcast (per-window background NDI) ----------------

        // Reconciliation triggered by:
        //   * App-wide setting flip (EnableBackgroundNdi)
        //   * Active tab switch in this window (BroadcastLayout fires)
        //   * Pack load completion that populates this window's layout
        //
        // The hidden window is created when the setting is on AND the
        // host's active tab has a broadcast layout with content; destroyed
        // otherwise.
        void ReconcileHiddenBroadcast()
        {
            bool settingEnabled = ApplicationSettings.Instance.EnableBackgroundNdi;
            bool hasContent = WindowContext?.BroadcastLayout?.Root != null;
            bool shouldExist = settingEnabled && hasContent;

            if (shouldExist && mHiddenBroadcast == null)
                CreateHiddenBroadcast();
            else if (!shouldExist && mHiddenBroadcast != null)
                DestroyHiddenBroadcast();
        }

        void CreateHiddenBroadcast()
        {
            try
            {
                mHiddenBroadcast = new Extensions.NDI.HiddenBroadcastWindow(WindowContext, this);
                mHiddenBroadcast.Show();
            }
            catch
            {
                mHiddenBroadcast = null;
            }
        }

        void DestroyHiddenBroadcast()
        {
            if (mHiddenBroadcast == null) return;
            try { mHiddenBroadcast.Close(); } catch { /* defensive */ }
            mHiddenBroadcast = null;
        }

        void OnWindowContextBroadcastChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(WindowContext.BroadcastLayout))
                Avalonia.Threading.Dispatcher.UIThread.Post(ReconcileHiddenBroadcast);
        }

        void OnAppSettingsBroadcastChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ApplicationSettings.EnableBackgroundNdi))
                Avalonia.Threading.Dispatcher.UIThread.Post(ReconcileHiddenBroadcast);
        }
    }
}
