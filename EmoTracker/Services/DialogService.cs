#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using EmoTracker.Services.Dialogs;

namespace EmoTracker.Services
{
    public static class DialogService
    {
        private static IDialogService mInstance =
            new AvaloniaDialogService();
        public static IDialogService Instance => mInstance;
        public static void SetBackend(IDialogService service) { mInstance = service; }
    }

    public class AvaloniaDialogService : IDialogService
    {
        private static Window? GetMainWindow() =>
            (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

        public bool? ShowYesNoCancel(string title, string message) => true;
        public bool ShowYesNo(string title, string message, bool defaultYes = true) => defaultYes;
        public void ShowOK(string title, string message) { }
        public string OpenFile(string filter, string initialDirectory) => null;
        public string SaveFile(string filter, string initialDirectory) => null;

        public async Task<bool?> ShowYesNoCancelAsync(string title, string message)
        {
            var result = await MessageDialog.ShowAsync(
                GetMainWindow(), title, message, MessageDialogButtons.YesNoCancel);
            return result switch
            {
                MessageDialogResult.Yes => (bool?)true,
                MessageDialogResult.No  => false,
                _                       => null,
            };
        }

        public async Task<bool> ShowYesNoAsync(string title, string message, bool defaultYes = true)
        {
            var result = await MessageDialog.ShowAsync(
                GetMainWindow(), title, message, MessageDialogButtons.YesNo, defaultYes);
            return result == MessageDialogResult.Yes;
        }

        public async Task ShowOKAsync(string title, string message)
        {
            await MessageDialog.ShowAsync(
                GetMainWindow(), title, message, MessageDialogButtons.Ok);
        }

        public async Task<string> OpenFileAsync(string filter, string initialDirectory)
        {
            var window = GetMainWindow();
            if (window == null) return null;
            var topLevel = TopLevel.GetTopLevel(window);
            if (topLevel == null) return null;

            IStorageFolder startFolder = null;
            try { startFolder = await topLevel.StorageProvider.TryGetFolderFromPathAsync(new Uri(initialDirectory)); }
            catch { }

            var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Open File",
                AllowMultiple = false,
                SuggestedStartLocation = startFolder,
                FileTypeFilter = ParseFilter(filter)
            });
            return files.Count > 0 ? files[0].Path.LocalPath : null;
        }

        public async Task<string> SaveFileAsync(string filter, string initialDirectory)
        {
            var window = GetMainWindow();
            if (window == null) return null;
            var topLevel = TopLevel.GetTopLevel(window);
            if (topLevel == null) return null;

            IStorageFolder startFolder = null;
            try { startFolder = await topLevel.StorageProvider.TryGetFolderFromPathAsync(new Uri(initialDirectory)); }
            catch { }

            var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Save File",
                SuggestedStartLocation = startFolder,
                FileTypeChoices = ParseFilter(filter)
            });
            return file?.Path.LocalPath;
        }

        private static IReadOnlyList<FilePickerFileType> ParseFilter(string wpfFilter)
        {
            var types = new List<FilePickerFileType>();
            if (string.IsNullOrEmpty(wpfFilter)) return types;

            var parts = wpfFilter.Split('|');
            for (int i = 0; i + 1 < parts.Length; i += 2)
            {
                var name = parts[i];
                var patterns = parts[i + 1].Split(';').Select(p => p.Trim()).ToList();
                types.Add(new FilePickerFileType(name) { Patterns = patterns });
            }
            return types;
        }
    }
}
