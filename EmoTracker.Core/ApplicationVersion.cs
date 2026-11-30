using System;
using System.Reflection;

namespace EmoTracker.Core;

public static class ApplicationVersion
{
    public static Version Current =>
        (Assembly.GetEntryAssembly() ?? typeof(ApplicationVersion).Assembly).GetName().Version ?? new Version();
}
