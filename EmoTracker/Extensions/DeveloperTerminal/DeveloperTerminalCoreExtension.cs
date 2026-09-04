using EmoTracker.Data.Sessions;
using System.Collections.Generic;
using System.Linq;

namespace EmoTracker.Extensions.DeveloperTerminal
{
    public sealed class DeveloperTerminalCoreExtension : IExtension
    {
        public string Name => "Terminal Core";
        public string UID => "emotracker_terminal_core";
        public int Priority => -1000;

        TrackerState mState;
        readonly List<TerminalCommand> mCommands = new();

        public IReadOnlyList<TerminalCommand> Commands => mCommands;

        public List<string> InputHistory { get; } = new();
        public int HistoryIndex { get; set; } = -1;
        public string Draft { get; set; } = "";

        public void OnAttachedToState(TrackerState state)
        {
            mState = state;
            mCommands.Clear();

            mCommands.Add(new TerminalCommand
            {
                Name = "clear",
                Description = "Clear the terminal scrollback for the bound state.",
                Execute = (s, _) => s?.Scripts.ClearLogCommand?.Execute(null),
            });

            mCommands.Add(new TerminalCommand
            {
                Name = "help",
                Description = "List every available slash command.",
                Execute = (s, _) =>
                {
                    if (s?.Scripts == null) return;
                    s.Scripts.Output("Available slash commands:");
                    var all = (ApplicationModel.Instance.ServicesFor(s)?.TerminalCommands
                               ?? System.Linq.Enumerable.Empty<TerminalCommand>())
                        .OrderBy(c => c.Name, System.StringComparer.OrdinalIgnoreCase);
                    foreach (var cmd in all)
                    {
                        var desc = string.IsNullOrEmpty(cmd.Description) ? "" : "  — " + cmd.Description;
                        s.Scripts.Output($"  /{cmd.Name}{desc}");
                    }
                    s.Scripts.Output("Anything that doesn't start with '/' is evaluated as a Lua statement.");
                },
            });

            mCommands.Add(new TerminalCommand
            {
                Name = "echo",
                Description = "Write the argument text directly to the scrollback.",
                Execute = (s, args) => s?.Scripts.Output(args ?? ""),
            });

            mCommands.Add(new TerminalCommand
            {
                Name = "history",
                Description = "Print this tab's input history (most recent last).",
                Execute = (s, _) =>
                {
                    if (s?.Scripts == null) return;
                    if (InputHistory.Count == 0)
                    {
                        s.Scripts.Output("(no history)");
                        return;
                    }
                    int pad = InputHistory.Count.ToString().Length;
                    for (int i = 0; i < InputHistory.Count; ++i)
                    {
                        var idx = (i + 1).ToString().PadLeft(pad);
                        s.Scripts.Output($"  {idx}  {InputHistory[i]}");
                    }
                },
            });
        }

        public void OnDetachedFromState(TrackerState state)
        {
            mState = null;
            mCommands.Clear();
            InputHistory.Clear();
            HistoryIndex = -1;
            Draft = "";
        }
    }
}
