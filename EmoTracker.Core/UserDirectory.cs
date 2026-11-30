using System;
using System.IO;

namespace EmoTracker.Core;

public class UserDirectory : Singleton<UserDirectory>
{
    readonly bool _dev = false;
    readonly string _path;
    readonly string _logPath;

    public static string Path => Instance._path;

    public static string LogPath => Instance._logPath;

    public static bool IsDevMode => Instance._dev;

    public UserDirectory()
    {
        // LocalApplicationData is ~/Library/Application Support on macOS and $XDG_DATA_HOME on Linux.
        var root = OperatingSystem.IsWindows()
            ? Environment.SpecialFolder.ApplicationData
            : Environment.SpecialFolder.LocalApplicationData;

        var folderName = OperatingSystem.IsLinux() ? "emotracker-lite" : "EmoTracker Lite";
        _path = System.IO.Path.Combine(Environment.GetFolderPath(root, Environment.SpecialFolderOption.DoNotVerify),
            folderName);

        // Logs change constantly, so on Windows they stay out of the roaming profile.
        var localRoot = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolderOption.DoNotVerify);
        _logPath = System.IO.Path.Combine(localRoot, folderName);

        if (Environment.CommandLine.Contains("-dev"))
        {
            _path = System.IO.Path.Combine(_path, "dev");
            _logPath = System.IO.Path.Combine(_logPath, "dev");
            _dev = true;
        }

        _logPath = System.IO.Path.Combine(_logPath, "logs");

        Directory.CreateDirectory(_path);
    }
}
