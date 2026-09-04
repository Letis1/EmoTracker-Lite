using EmoTracker.Data.Sessions;
using System;

namespace EmoTracker.Extensions
{
    public sealed class TerminalCommand
    {
        public string Name { get; init; }

        public string Description { get; init; }

        public Action<TrackerState, string> Execute { get; init; }
    }
}
