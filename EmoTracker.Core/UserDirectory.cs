using EmoTracker.Core.Services;
using System;
using System.IO;

namespace EmoTracker.Core
{
    public class UserDirectory : Singleton<UserDirectory>
    {
        bool mbDev = false;
        string mPath;
        string mLogPath;

        public static string Path
        {
            get { return Instance.mPath; }
        }

        public static string LogPath
        {
            get { return Instance.mLogPath; }
        }

        public static bool IsDevMode
        {
            get { return Instance.mbDev; }
        }

        public UserDirectory()
        {
            // LocalApplicationData is ~/Library/Application Support on macOS and $XDG_DATA_HOME on Linux.
            Environment.SpecialFolder root = OperatingSystem.IsWindows()
                ? Environment.SpecialFolder.ApplicationData
                : Environment.SpecialFolder.LocalApplicationData;

            string folderName = OperatingSystem.IsLinux() ? "emotracker-lite" : "EmoTracker Lite";
            mPath = System.IO.Path.Combine(Environment.GetFolderPath(root, Environment.SpecialFolderOption.DoNotVerify), folderName);

            // Logs change constantly, so on Windows they stay out of the roaming profile.
            string localRoot = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
            mLogPath = System.IO.Path.Combine(localRoot, folderName);

            if (Environment.CommandLine.Contains("-dev"))
            {
                mPath = System.IO.Path.Combine(mPath, "dev");
                mLogPath = System.IO.Path.Combine(mLogPath, "dev");
                mbDev = true;
            }

            mLogPath = System.IO.Path.Combine(mLogPath, "logs");

            Directory.CreateDirectory(mPath);
        }
    }
}
