using EmoTracker.Data.Sessions;
using System;

namespace EmoTracker.Extensions
{
    /// <summary>
    /// One slash command contributed to the developer terminal.
    /// Slash commands are typed as <c>/name args...</c> in the developer
    /// terminal's input field; the terminal parses out the name (no
    /// leading slash) and dispatches to the matching command's
    /// <see cref="Execute"/> delegate with the rest of the input
    /// passed as a single arg string. Splitting / parsing of args is
    /// the command's responsibility.
    /// </summary>
    public sealed class TerminalCommand
    {
        /// <summary>Slash-command name, no leading slash. Matched case-insensitively.</summary>
        public string Name { get; init; }

        /// <summary>One-line description shown by <c>/help</c>.</summary>
        public string Description { get; init; }

        /// <summary>
        /// Invoked when the user types <c>/Name args</c>. The
        /// <c>state</c> is the <see cref="TrackerState"/> the terminal
        /// is currently bound to (the user's selected tab via the
        /// terminal's state picker, NOT necessarily the active window's
        /// active tab); commands operate against that state. The
        /// <c>args</c> string is everything after the first whitespace
        /// following the command name, or empty if the user typed only
        /// <c>/Name</c>.
        /// </summary>
        public Action<TrackerState, string> Execute { get; init; }
    }
}
