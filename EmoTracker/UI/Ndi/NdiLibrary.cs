using EmoTracker.Core.Services;
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace EmoTracker.UI.Ndi;

static class NdiLibrary
{
    static bool _initialized;

    public static void EnsureRuntimeOnPath()
    {
        if (_initialized) { return; }

        _initialized = true;

        // The wrapper owns its resolver. These names match its app-directory probes.
        if (OperatingSystem.IsMacOS())
        {
            LinkRuntime("libNDILib.dylib", "/usr/local/lib/libndi.dylib", "/opt/homebrew/lib/libndi.dylib");
            return;
        }

        if (OperatingSystem.IsLinux())
        {
            LinkRuntime("libndi.so", FindLinuxRuntime(),
                "/usr/local/lib/libndi.so.6", "/usr/local/lib/libndi.so.5",
                "/usr/lib/libndi.so.6", "/usr/lib/libndi.so.5");
            return;
        }

        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) { return; }

        string[] runtimeEnvVars =
        [
            "NDI_RUNTIME_DIR_V6",
            "NDI_RUNTIME_DIR_V5",
        ];

        foreach (var envVar in runtimeEnvVars)
        {
            var dir = Environment.GetEnvironmentVariable(envVar);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            {
                dir = Environment.GetEnvironmentVariable(envVar, EnvironmentVariableTarget.Machine);
            }

            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) { continue; }

            var currentPath = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;

            if (currentPath.IndexOf(dir, StringComparison.OrdinalIgnoreCase) < 0)
            {
                Environment.SetEnvironmentVariable("PATH", dir + Path.PathSeparator + currentPath);
            }

            return;
        }
    }

    static void LinkRuntime(string name, params string[] candidates)
    {
        try
        {
            var link = new FileInfo(Path.Combine(AppContext.BaseDirectory, name));
            if (link.Exists || link.LinkTarget != null) { return; }

            foreach (var candidate in candidates)
            {
                if (!File.Exists(candidate)) { continue; }
                File.CreateSymbolicLink(link.FullName, candidate);
                return;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Debug(e, "Could not link the NDI runtime");
        }
    }

    static string FindLinuxRuntime()
    {
        try
        {
            var executable = File.Exists("/sbin/ldconfig") ? "/sbin/ldconfig" : "/usr/sbin/ldconfig";
            using var process = Process.Start(new ProcessStartInfo(executable, "-p")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
            });
            if (process == null) { return null; }
            var output = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit(2000))
            {
                process.Kill();
                return null;
            }

            foreach (var line in output.GetAwaiter().GetResult().Split('\n'))
            {
                var separator = line.IndexOf("=>", StringComparison.Ordinal);
                if (separator < 0 || !line.TrimStart().StartsWith("libndi.so", StringComparison.Ordinal)) { continue; }
                var path = line[(separator + 2)..].Trim();
                if (Path.IsPathFullyQualified(path) && File.Exists(path)) { return path; }
            }
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        {
            Log.Debug(e, "Could not read the dynamic linker cache for NDI");
        }

        return null;
    }
}
