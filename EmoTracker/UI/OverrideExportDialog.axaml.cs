#nullable enable
using EmoTracker.Core;
using EmoTracker.UI.Media.Utility;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace EmoTracker.UI;

public partial class OverrideExportDialog : Window
{
    public class FileRecord(string path) : ObservableObject
    {
        public bool ExportOverride
        {
            get;
            set => SetProperty(ref field, value);
        } = false;

        public string Path { get; } = path;

        public IImage? PreviewSource
        {
            get;
            set => SetProperty(ref field, value);
        }

        public string? ToolTip
        {
            get;
            set => SetProperty(ref field, value);
        }
    }

    public static readonly IValueConverter ExportOverrideToBackgroundConverter =
        new FuncValueConverter<bool, IBrush>(v =>
            v ? new SolidColorBrush(Color.Parse("#353535")) : Brushes.Transparent);

    public static readonly IValueConverter ExportOverrideToForegroundConverter =
        new FuncValueConverter<bool, IBrush>(v =>
            v ? new SolidColorBrush(Color.Parse("#00ff00")) : Brushes.WhiteSmoke);

    readonly List<FileRecord> _fileRecords;

    public ObservableCollection<FileRecord> Records { get; }

    public string? FilterText
    {
        get;
        set
        {
            field = value;
            RefreshFilter();
        }
    }

    public OverrideExportDialog()
    {
        _fileRecords = [];

        if (ApplicationModel.Instance.ActiveGamePackage != null)
        {
            foreach (var file in ApplicationModel.Instance.ActiveGamePackage.ContentFiles)
            {
                _fileRecords.Add(new FileRecord(file));
            }
        }

        Records = new ObservableCollection<FileRecord>(_fileRecords);

        InitializeComponent();
        DataContext = this;

        _ = LoadFileIconsAsync();
    }

    async Task LoadFileIconsAsync()
    {
        var package = ApplicationModel.Instance.ActiveGamePackage;
        if (package == null) { return; }

        foreach (var record in _fileRecords)
        {
            var file = record.Path;
            IImage? img = null;
            var isImagePreview = false;

            await Task.Run(() =>
            {
                img = IconUtility.GetImage(
                    package.OpenContent(file));
                isImagePreview = img != null;

                if (img == null)
                {
                    var ext = Path.GetExtension(file)
                        .TrimStart('.')
                        .ToLowerInvariant();
                    img = IconUtility.GetImage(
                        new Uri($"avares://EmoTrackerLite/Resources/filetype_{ext}.png"));
                }
            });

            if (img != null)
            {
                record.PreviewSource = img;
                if (isImagePreview)
                {
                    record.ToolTip = file;
                }
            }
        }
    }

    void RefreshFilter()
    {
        var filtered = string.IsNullOrWhiteSpace(FilterText)
            ? _fileRecords
            :
            [
                .. _fileRecords.Where(r =>
                    r.Path.Contains(FilterText, StringComparison.OrdinalIgnoreCase)),
            ];

        Records.Clear();
        foreach (var record in filtered)
        {
            Records.Add(record);
        }
    }

    void ExportOverridesButton_Click(object? sender, RoutedEventArgs e)
    {
        foreach (var record in _fileRecords)
        {
            if (record.ExportOverride)
            {
                ApplicationModel.Instance.ActiveGamePackage?.ExportUserOverride(record.Path);
                Close();
            }
        }
    }
}
