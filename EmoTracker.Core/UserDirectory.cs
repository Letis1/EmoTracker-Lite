using EmoTracker.Core.Services;
using System;
using System.IO;

namespace EmoTracker.Core
{
    public class UserDirectory : Singleton<UserDirectory>
    {
        bool mbDev = false;
        string mPath;

        public static string Path
        {
            get { return Instance.mPath; }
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

            string rootPath = Environment.GetFolderPath(root, Environment.SpecialFolderOption.DoNotVerify);
            mPath = System.IO.Path.Combine(rootPath, OperatingSystem.IsLinux() ? "emotracker-lite" : "EmoTracker Lite");

            if (Environment.CommandLine.Contains("-dev"))
            {
                mPath = System.IO.Path.Combine(mPath, "dev");
                mbDev = true;
            }

            Directory.CreateDirectory(mPath);
        }
    }
}
