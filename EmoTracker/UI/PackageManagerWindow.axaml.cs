using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using EmoTracker.Data.Packages;
using System;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;

namespace EmoTracker.UI
{
    public partial class PackageManagerWindow : Window, INotifyPropertyChanged
    {
        public static readonly IValueConverter CountGreaterThanZeroConverter =
            new FuncValueConverter<int, bool>(count => count > 0);

        public static readonly IValueConverter StatusTextConverter =
            new FuncValueConverter<PackageRepositoryEntry.PackageStatus, string>(status => status switch
            {
                PackageRepositoryEntry.PackageStatus.Installed => "Installed",
                PackageRepositoryEntry.PackageStatus.UpdateAvailable => "Update Available",
                PackageRepositoryEntry.PackageStatus.DownloadError => "Download Error",
                _ => "Available"
            });

        public static readonly IValueConverter StatusBrushConverter =
            new FuncValueConverter<PackageRepositoryEntry.PackageStatus, IBrush>(status => status switch
            {
                PackageRepositoryEntry.PackageStatus.Installed => Brushes.Lime,
                PackageRepositoryEntry.PackageStatus.UpdateAvailable => Brushes.Yellow,
                PackageRepositoryEntry.PackageStatus.DownloadError => Brushes.Red,
                _ => Brushes.WhiteSmoke
            });

        public new event PropertyChangedEventHandler PropertyChanged;

        private bool _isShiftHeld;
        public bool IsShiftHeld
        {
            get => _isShiftHeld;
            private set
            {
                if (_isShiftHeld != value)
                {
                    _isShiftHeld = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsShiftHeld)));
                }
            }
        }

        private readonly DispatcherTimer _searchDelayTimer;
        readonly DispatcherTimer _statusTimer;

        public PackageManagerWindow()
        {
            InitializeComponent();

            _searchDelayTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _searchDelayTimer.Tick += (_, _) =>
            {
                _searchDelayTimer.Stop();
                if (this.FindControl<TextBox>("SearchTextBox") is TextBox tb)
                    ApplicationModel.Instance.PackFilterText = tb.Text;
            };

            var clearButton = this.FindControl<Button>("SearchClearButton");

            if (this.FindControl<TextBox>("SearchTextBox") is TextBox searchBox)
            {
                searchBox.Text = ApplicationModel.Instance.PackFilterText;
                searchBox.TextChanged += (_, _) =>
                {
                    _searchDelayTimer.Stop();
                    _searchDelayTimer.Start();
                    if (clearButton != null)
                        clearButton.IsVisible = !string.IsNullOrEmpty(searchBox.Text);
                };

                if (clearButton != null)
                {
                    clearButton.IsVisible = !string.IsNullOrEmpty(searchBox.Text);
                    clearButton.Click += (_, _) =>
                    {
                        searchBox.Text = string.Empty;
                        searchBox.Focus();
                    };
                }
            }

            ApplicationModel.Instance.PropertyChanged += ApplicationModel_PropertyChanged;
            UpdateFilterButtonClasses();

            PackageManager.Instance.PropertyChanged += PackageManager_PropertyChanged;
            if (ApplicationModel.Instance.AvailablePackageRows is INotifyCollectionChanged rows)
            {
                rows.CollectionChanged += AvailablePackageRows_CollectionChanged;
            }
            UpdateEmptyListText();

            _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _statusTimer.Tick += (_, _) => UpdateCatalogStatusText();
            _statusTimer.Start();
            UpdateCatalogStatusText();
        }

        private void ApplicationModel_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ApplicationModel.AvailablePackageViewFilter))
                UpdateFilterButtonClasses();
            if (e.PropertyName is nameof(ApplicationModel.AvailablePackageViewFilter)
                or nameof(ApplicationModel.PackFilterText))
            {
                UpdateEmptyListText();
            }
        }

        private void PackageManager_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(PackageManager.LastCatalogRefreshUtc) or nameof(PackageManager.IsCatalogRefreshing))
            {
                UpdateEmptyListText();
            }
            if (e.PropertyName is nameof(PackageManager.LastCatalogRefreshUtc) or nameof(PackageManager.CatalogStatus))
            {
                UpdateCatalogStatusText();
            }
        }

        private void UpdateFilterButtonClasses()
        {
            var filter = ApplicationModel.Instance.AvailablePackageViewFilter.ToString();
            SetFilterActive("FilterAllButton", filter == "All");
            SetFilterActive("FilterInstalledButton", filter == "Installed");
            SetFilterActive("FilterUpdateButton", filter == "InstalledAndHasUpdate");
        }

        private void SetFilterActive(string buttonName, bool active)
        {
            if (this.FindControl<Button>(buttonName) is Button btn)
            {
                if (active)
                {
                    if (!btn.Classes.Contains("active"))
                        btn.Classes.Add("active");
                }
                else
                {
                    btn.Classes.Remove("active");
                }
            }
        }

        void AvailablePackageRows_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e) =>
            UpdateEmptyListText();

        void UpdateEmptyListText()
        {
            if (this.FindControl<TextBlock>("EmptyListText") is not TextBlock text) { return; }

            ApplicationModel model = ApplicationModel.Instance;
            PackageManager manager = PackageManager.Instance;
            bool hasCatalog = manager.LastCatalogRefreshUtc.HasValue;
            text.IsVisible = !model.AvailablePackageRows.Any();
            if (!text.IsVisible) { return; }

            string notDownloaded = manager.IsCatalogRefreshing
                ? "Downloading the package list..."
                : "The package list has not been downloaded yet. Click Refresh to download it.";
            text.Text = model.AvailablePackageViewFilter switch
            {
                _ when !string.IsNullOrWhiteSpace(model.PackFilterText) => "No packages match your search.",
                ApplicationModel.AvailablePackageViewFilterType.Installed => "No packages are installed.",
                ApplicationModel.AvailablePackageViewFilterType.InstalledAndHasUpdate when hasCatalog =>
                    "All installed packages are up to date.",
                _ when !hasCatalog => notDownloaded,
                _ => "No packages are available."
            };
        }

        void UpdateCatalogStatusText()
        {
            if (this.FindControl<TextBlock>("CatalogStatusText") is not TextBlock text) { return; }

            PackageManager manager = PackageManager.Instance;
            DateTime? refreshedUtc = manager.LastCatalogRefreshUtc;
            text.Text = manager.CatalogStatus ?? FormatLastRefresh(refreshedUtc);
            ToolTip.SetTip(text, refreshedUtc?.ToLocalTime().ToString("f"));
        }

        static string FormatLastRefresh(DateTime? refreshedUtc)
        {
            if (!refreshedUtc.HasValue) { return "Not downloaded yet"; }

            TimeSpan age = DateTime.UtcNow - refreshedUtc.Value;
            if (age.TotalMinutes < 1) { return "Updated just now"; }
            if (age.TotalHours < 1) { return $"Updated {Plural((int)age.TotalMinutes, "minute")} ago"; }
            if (age.TotalDays < 1) { return $"Updated {Plural((int)age.TotalHours, "hour")} ago"; }
            return $"Updated {Plural((int)age.TotalDays, "day")} ago";
        }

        static string Plural(int count, string unit) => count == 1 ? $"1 {unit}" : $"{count} {unit}s";

        async void RefreshCatalogButton_Click(object sender, RoutedEventArgs e) =>
            await PackageManager.Instance.RefreshRemoteRepositoriesAsync();

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            IsShiftHeld = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
            base.OnPointerMoved(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            IsShiftHeld = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
            base.OnKeyDown(e);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            IsShiftHeld = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
            base.OnKeyUp(e);
        }

        protected override void OnClosed(EventArgs e)
        {
            _statusTimer.Stop();
            ApplicationModel.Instance.PropertyChanged -= ApplicationModel_PropertyChanged;
            PackageManager.Instance.PropertyChanged -= PackageManager_PropertyChanged;
            if (ApplicationModel.Instance.AvailablePackageRows is INotifyCollectionChanged rows)
            {
                rows.CollectionChanged -= AvailablePackageRows_CollectionChanged;
            }
            base.OnClosed(e);
        }
    }
}
