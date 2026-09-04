using System;
using System.IO;
using System.Runtime.InteropServices;

namespace EmoTracker.Extensions.NDI
{
    internal static class NdiLibrary
    {
        private static bool _initialized;

        public static void EnsureRuntimeOnPath()
        {
            if (_initialized)
                return;
            _initialized = true;

            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                return;

            string[] runtimeEnvVars =
            {
                "NDI_RUNTIME_DIR_V6",
                "NDI_RUNTIME_DIR_V5",
            };

            foreach (string envVar in runtimeEnvVars)
            {
                string dir = Environment.GetEnvironmentVariable(envVar);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                    dir = Environment.GetEnvironmentVariable(envVar, EnvironmentVariableTarget.Machine);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                    continue;

                string currentPath = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;

                if (currentPath.IndexOf(dir, StringComparison.OrdinalIgnoreCase) < 0)
                    Environment.SetEnvironmentVariable("PATH", dir + Path.PathSeparator + currentPath);

                return;
            }
        }
    }
}
