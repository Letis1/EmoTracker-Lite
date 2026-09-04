using Microsoft.Win32;
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace EmoTracker.Services.Updates
{
    internal static class WindowsCfaChecker
    {
        private const string CfaKeyPath =
            @"SOFTWARE\Microsoft\Windows Defender\Windows Defender Exploit Guard\Controlled Folder Access";
        private const string CfaValueName = "EnableControlledFolderAccess";

        private const int CfaEnabled = 1;

        public static bool IsBlockingPath(string directoryPath)
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                return false;

            return IsBlockingPathOnWindows(directoryPath);
        }

        [SupportedOSPlatform("windows")]
        private static bool IsBlockingPathOnWindows(string directoryPath)
        {
            return IsCfaEnabled() && IsInDefaultProtectedFolder(directoryPath);
        }

        [SupportedOSPlatform("windows")]
        private static bool IsCfaEnabled()
        {
            try
            {
                using RegistryKey key = Registry.LocalMachine.OpenSubKey(CfaKeyPath);
                if (key?.GetValue(CfaValueName) is int value)
                    return value == CfaEnabled;
            }
            catch
            {
            }
            return false;
        }

        private static bool IsInDefaultProtectedFolder(string path)
        {
            string normalized = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);

            Environment.SpecialFolder[] defaultProtected =
            [
                Environment.SpecialFolder.Desktop,
                Environment.SpecialFolder.MyDocuments,
                Environment.SpecialFolder.MyPictures,
                Environment.SpecialFolder.MyVideos,
                Environment.SpecialFolder.MyMusic,
            ];

            foreach (Environment.SpecialFolder folder in defaultProtected)
            {
                string folderPath = Environment.GetFolderPath(folder);
                if (string.IsNullOrEmpty(folderPath)) continue;

                string normalizedFolder = Path.GetFullPath(folderPath).TrimEnd(Path.DirectorySeparatorChar);
                if (normalized.StartsWith(normalizedFolder, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }
    }
}
