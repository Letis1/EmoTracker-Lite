using System;
using System.Diagnostics;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;

namespace EmoTracker.Services
{
    public static class WindowService
    {
        private static Avalonia.Controls.Window MainWindow =>
            (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

        public static void FocusMainWindow()
        {
            MainWindow?.Focus();
        }

        public static void SetCursor(Cursor cursor)
        {
            var win = MainWindow;
            if (win != null)
            {
                win.UpdateLayout();
                win.Cursor = cursor;
            }
        }

        public static void OpenFolder(string path)
        {
            if (OperatingSystem.IsWindows())
                Process.Start("explorer.exe", path);
            else if (OperatingSystem.IsMacOS())
                Process.Start("open", path);
            else
                Process.Start("xdg-open", path);
        }

        public static void OpenUrl(string url)
        {
            if (OperatingSystem.IsWindows())
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            else if (OperatingSystem.IsMacOS())
                Process.Start("open", url);
            else
                Process.Start("xdg-open", url);
        }
    }
}
