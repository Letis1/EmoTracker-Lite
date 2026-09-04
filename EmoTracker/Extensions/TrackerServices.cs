using System.Collections.Generic;
using EmoTracker.Core.Services;
using EmoTracker.Data.Sessions;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Extensions
{
    /// <summary>
    /// The services a <see cref="TrackerState"/> owns: one set per state,
    /// attached when the state is registered and detached when it goes away.
    /// </summary>
    public sealed class TrackerServices
    {
        public NoteTaking.NoteTakingExtension Notes { get; } = new NoteTaking.NoteTakingExtension();
        public VariantSwitcher.VariantSwitcherExtension VariantSwitcher { get; } = new VariantSwitcher.VariantSwitcherExtension();
        public AutoTracker.AutoTrackerExtension AutoTracker { get; } = new AutoTracker.AutoTrackerExtension();

        public DeveloperTerminal.DeveloperTerminalCoreExtension TerminalCore { get; } = new DeveloperTerminal.DeveloperTerminalCoreExtension();
        public DeveloperTerminal.DeveloperTerminalLuaExtension TerminalLua { get; } = new DeveloperTerminal.DeveloperTerminalLuaExtension();
        public DeveloperTerminal.DeveloperTerminalPackToolsExtension TerminalPackTools { get; } = new DeveloperTerminal.DeveloperTerminalPackToolsExtension();

        public IReadOnlyList<IExtension> TerminalContributors
            => new IExtension[] { TerminalCore, TerminalLua, TerminalPackTools };

        /// <summary>Every slash command the developer terminal offers.</summary>
        public IEnumerable<TerminalCommand> TerminalCommands
        {
            get
            {
                foreach (var source in new[] { TerminalCore.Commands, TerminalLua.Commands, TerminalPackTools.Commands })
                {
                    if (source == null) continue;
                    foreach (var command in source)
                        if (command?.Name != null) yield return command;
                }
            }
        }

        /// <summary>Status-bar order.</summary>
        public IReadOnlyList<IExtension> All => new IExtension[] { Notes, VariantSwitcher, AutoTracker };

        public void Attach(TrackerState state)
        {
            Notes.OnAttachedToState(state);
            VariantSwitcher.OnAttachedToState(state);
            AutoTracker.OnAttachedToState(state);
            TerminalCore.OnAttachedToState(state);
            TerminalLua.OnAttachedToState(state);
            TerminalPackTools.OnAttachedToState(state);
        }

        public void Detach(TrackerState state)
        {
            try { TerminalPackTools.OnDetachedFromState(state); } catch (System.Exception e) { Log.Warn("Terminal pack tools failed to detach: {0}", e); }
            try { TerminalLua.OnDetachedFromState(state); } catch (System.Exception e) { Log.Warn("Terminal Lua failed to detach: {0}", e); }
            try { TerminalCore.OnDetachedFromState(state); } catch (System.Exception e) { Log.Warn("Terminal core failed to detach: {0}", e); }
            try { AutoTracker.OnDetachedFromState(state); } catch (System.Exception e) { Log.Warn("Auto-tracker failed to detach: {0}", e); }
            try { VariantSwitcher.OnDetachedFromState(state); } catch (System.Exception e) { Log.Warn("Variant switcher failed to detach: {0}", e); }
            try { Notes.OnDetachedFromState(state); } catch (System.Exception e) { Log.Warn("Notes failed to detach: {0}", e); }
        }

        /// <summary>
        /// Notes are the only per-state service with anything to store.
        /// </summary>
        public JToken SaveNotes() => Notes.SerializeToJson();

        /// <summary>
        /// Passing a null token clears the site, so a save that carries no
        /// notes replaces whatever the session had rather than merging.
        /// </summary>
        public void LoadNotes(JToken token) => Notes.DeserializeFromJson(token);
    }
}
