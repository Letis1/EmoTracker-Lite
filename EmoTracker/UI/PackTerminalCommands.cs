using Avalonia.Threading;
using EmoTracker.Core.Services;
using EmoTracker.Data;
using EmoTracker.Data.Items;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Sessions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace EmoTracker.UI
{
    static class PackTerminalCommands
    {
        public static void AddTo(List<TerminalCommand> commands)
        {
            commands.Add(new TerminalCommand
            {
                Name = "state",
                Description = "Show bound state info (id, name, pack, variant, dirty flag, catalog sizes).",
                Execute = CmdState,
            });
            commands.Add(new TerminalCommand
            {
                Name = "pack",
                Description = "Show loaded pack metadata (name, UID, author, version, platform, available variants).",
                Execute = CmdPack,
            });
            commands.Add(new TerminalCommand
            {
                Name = "find",
                Description = "Find an item or location by code. Usage: /find <code>",
                Execute = CmdFind,
            });
            commands.Add(new TerminalCommand
            {
                Name = "items",
                Description = "List items in the bound state's catalog. Usage: /items [filter]",
                Execute = CmdItems,
            });
            commands.Add(new TerminalCommand
            {
                Name = "locations",
                Description = "List locations in the bound state's catalog. Usage: /locations [filter]",
                Execute = CmdLocations,
            });

            commands.Add(new TerminalCommand
            {
                Name = "reload",
                Description = "Re-run pack load on the bound state.",
                Execute = CmdReload,
            });
            commands.Add(new TerminalCommand
            {
                Name = "variant",
                Description = "Switch the bound state's variant. Usage: /variant <variantUid>",
                Execute = CmdVariant,
            });
            commands.Add(new TerminalCommand
            {
                Name = "refreshacc",
                Description = "Force a LocationDatabase.RefeshAccessibility() on the bound state.",
                Execute = CmdRefreshAccessibility,
            });

            commands.Add(new TerminalCommand
            {
                Name = "save",
                Description = "Save the open tracker's progress. Usage: /save <path>",
                Execute = CmdSave,
            });
            commands.Add(new TerminalCommand
            {
                Name = "load",
                Description = "Load a save file in place of the open tracker. Usage: /load <path>",
                Execute = CmdLoad,
            });
            commands.Add(new TerminalCommand
            {
                Name = "set",
                Description = "Set a per-state SessionSettings flag. Usage: /set <key> <true|false>",
                Execute = CmdSet,
            });
            commands.Add(new TerminalCommand
            {
                Name = "get",
                Description = "Read a per-state SessionSettings flag. Usage: /get <key>",
                Execute = CmdGet,
            });
        }

        static void CmdState(TrackerState state, string args)
        {
            if (state?.Scripts == null) return;
            var pi = state.PackageInstance;
            var pkg = pi?.GamePackage;
            state.Scripts.Output($"State id    : {state.Id}");
            state.Scripts.Output($"State name  : {state.Name ?? "(unnamed)"}");
            state.Scripts.Output($"Dirty       : {state.IsDirty}");
            state.Scripts.Output($"Pack        : {pkg?.DisplayName ?? "(none)"}{(pkg != null ? " (" + pkg.UniqueId + ")" : "")}");
            state.Scripts.Output($"Variant     : {pi?.ActiveVariant?.DisplayName ?? "(none)"}{(pi?.ActiveVariant != null ? " (" + pi.ActiveVariant.UniqueId + ")" : "")}");
            state.Scripts.Output($"Items       : {state.Items.Items.Count()}");
            state.Scripts.Output($"Locations   : {state.Locations.AllLocations.Count()}");
            state.Scripts.Output($"Maps        : {state.Maps.Maps.Count()}");
        }

        static void CmdPack(TrackerState state, string args)
        {
            if (state?.Scripts == null) return;
            var pi = state.PackageInstance;
            var pkg = pi?.GamePackage;
            if (pkg == null)
            {
                state.Scripts.OutputWarning("No pack loaded on this state.");
                return;
            }
            state.Scripts.Output($"Display name : {pkg.DisplayName}");
            state.Scripts.Output($"Unique ID    : {pkg.UniqueId}");
            state.Scripts.Output($"Author       : {pkg.Author}");
            state.Scripts.Output($"Version      : {pkg.Version}");
            state.Scripts.Output($"Platform     : {pkg.Platform}");
            state.Scripts.Output($"Game         : {pkg.Game}");
            state.Scripts.Output($"Active variant: {pi.ActiveVariant?.DisplayName ?? "(none)"} ({pi.ActiveVariant?.UniqueId ?? "-"})");
            var variants = pkg.AvailableVariants?.ToList();
            if (variants != null && variants.Count > 0)
            {
                state.Scripts.Output("Available variants:");
                foreach (var v in variants)
                {
                    var marker = ReferenceEquals(v, pi.ActiveVariant) ? "* " : "  ";
                    state.Scripts.Output($"  {marker}{v.DisplayName} ({v.UniqueId})");
                }
            }
        }

        static void CmdFind(TrackerState state, string args)
        {
            if (state?.Scripts == null) return;
            var code = args?.Trim();
            if (string.IsNullOrEmpty(code))
            {
                state.Scripts.OutputError("Usage: /find <code>");
                return;
            }

            int hits = 0;
            foreach (var item in state.Items.Items.OfType<ItemBase>())
            {
                uint count = item.ProvidesCode(code);
                if (count > 0)
                {
                    state.Scripts.Output(
                        $"item   {item.GetType().Name,-22} name=\"{item.Name}\" provides count={count}");
                    hits++;
                }
            }
            foreach (var loc in state.Locations.AllLocations)
            {
                if ((loc.Name ?? "").Contains(code, StringComparison.OrdinalIgnoreCase))
                {
                    state.Scripts.Output(
                        $"loc    name=\"{loc.Name}\"  accessibility={loc.AccessibilityLevel}");
                    hits++;
                }
            }
            if (hits == 0)
                state.Scripts.OutputWarning($"No matches for code: {code}");
        }

        static void CmdItems(TrackerState state, string args)
        {
            if (state?.Scripts == null) return;
            string filter = args?.Trim() ?? "";
            int shown = 0;
            foreach (var item in state.Items.Items.OfType<ItemBase>())
            {
                if (filter.Length > 0 &&
                    !((item.Name ?? "").Contains(filter, StringComparison.OrdinalIgnoreCase)))
                    continue;
                state.Scripts.Output($"  {item.GetType().Name,-22} \"{item.Name}\"");
                shown++;
                if (shown >= 200)
                {
                    state.Scripts.Output($"  … (truncated at 200)");
                    return;
                }
            }
            state.Scripts.Output($"({shown} item{(shown == 1 ? "" : "s")})");
        }

        static void CmdLocations(TrackerState state, string args)
        {
            if (state?.Scripts == null) return;
            string filter = args?.Trim() ?? "";
            int shown = 0;
            foreach (var loc in state.Locations.AllLocations)
            {
                if (filter.Length > 0 &&
                    !((loc.Name ?? "").Contains(filter, StringComparison.OrdinalIgnoreCase)))
                    continue;
                int sectionCount = 0; foreach (var _ in loc.Sections) sectionCount++;
                state.Scripts.Output(
                    $"  {loc.AccessibilityLevel,-15} \"{loc.Name}\"  (sections={sectionCount})");
                shown++;
                if (shown >= 200)
                {
                    state.Scripts.Output($"  … (truncated at 200)");
                    return;
                }
            }
            state.Scripts.Output($"({shown} location{(shown == 1 ? "" : "s")})");
        }

        static void CmdReload(TrackerState state, string args)
        {
            if (state?.Scripts == null) return;
            try
            {
                state.Reload();
                state.Scripts.Output("Reload complete.");
            }
            catch (Exception ex)
            {
                state.Scripts.OutputError("Reload failed: " + ex.Message);
            }
        }

        static void CmdVariant(TrackerState state, string args)
        {
            if (state?.Scripts == null) return;
            var uid = args?.Trim();
            if (string.IsNullOrEmpty(uid))
            {
                state.Scripts.OutputError("Usage: /variant <variantUid>");
                return;
            }
            var pkg = state.PackageInstance?.GamePackage;
            if (pkg == null) { state.Scripts.OutputError("No pack loaded."); return; }

            var variant = pkg.FindVariant(uid);
            if (variant == null)
            {
                state.Scripts.OutputError($"Unknown variant: {uid}");
                state.Scripts.Output("Available:");
                foreach (var v in pkg.AvailableVariants)
                    state.Scripts.Output($"  {v.UniqueId} — {v.DisplayName}");
                return;
            }

            try
            {
                state.ActivatePackage(pkg, variant);
                state.Scripts.Output($"Switched variant to {variant.DisplayName} ({variant.UniqueId}).");
            }
            catch (Exception ex)
            {
                state.Scripts.OutputError("Variant switch failed: " + ex.Message);
            }
        }

        static void CmdRefreshAccessibility(TrackerState state, string args)
        {
            if (state?.Scripts == null) return;
            try
            {
                state.Locations.RefreshAccessibility();
                state.Scripts.Output("Accessibility refreshed.");
            }
            catch (Exception ex)
            {
                state.Scripts.OutputError("Accessibility refresh failed: " + ex.Message);
            }
        }

        static void CmdSave(TrackerState state, string args)
        {
            if (state?.Scripts == null) return;
            var path = args?.Trim();
            if (string.IsNullOrEmpty(path))
            {
                state.Scripts.OutputError("Usage: /save <path>");
                return;
            }
            Dispatcher.UIThread.Post(() => ApplicationModel.Instance.SaveProgress(path));
            state.Scripts.Output($"Saving to {path}.");
        }

        static void CmdLoad(TrackerState state, string args)
        {
            if (state?.Scripts == null) return;
            var path = args?.Trim();
            if (string.IsNullOrEmpty(path))
            {
                state.Scripts.OutputError("Usage: /load <path>");
                return;
            }
            Dispatcher.UIThread.Post(() => LoadOnUi(path));
        }

        // Loading shows dialogs and replaces the active state, so it runs on the UI and reports to the new state.
        static async void LoadOnUi(string path)
        {
            string failure;
            try
            {
                failure = await ApplicationModel.Instance.LoadSaveFileAsync(path);
            }
            catch (Exception ex)
            {
                failure = ex.Message;
            }

            TrackerState loaded = ApplicationModel.Instance.PrimaryState;
            if (loaded == null) { return; }

            TrackerDispatch.Post(() =>
            {
                if (failure == null)
                {
                    loaded.Scripts?.Output($"Loaded {path}.");
                }
                else
                {
                    loaded.Scripts?.OutputError("Load failed: " + failure);
                }
            });
        }

        static readonly string[] SessionSettingsKeys =
        {
            nameof(SessionSettings.IgnoreAllLogic),
            nameof(SessionSettings.DisplayAllLocations),
            nameof(SessionSettings.AlwaysAllowClearing),
            nameof(SessionSettings.AutoUnpinLocationsOnClear),
            nameof(SessionSettings.PinLocationsOnItemCapture),
            nameof(SessionSettings.MapEnabled),
            nameof(SessionSettings.SwapLeftRight),
        };

        static void CmdSet(TrackerState state, string args)
        {
            if (state?.Scripts == null) return;
            var parts = (args ?? "").Trim().Split(new[] { ' ', '\t' }, 2,
                StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2)
            {
                state.Scripts.OutputError("Usage: /set <key> <true|false>");
                state.Scripts.Output("Available keys: " + string.Join(", ", SessionSettingsKeys));
                return;
            }

            var key = parts[0];
            var rawVal = parts[1];

            var prop = ResolveSessionSettingsProperty(state, key);
            if (prop == null) return;

            if (!bool.TryParse(rawVal, out bool boolVal))
            {
                state.Scripts.OutputError($"Value must be true or false (got: {rawVal})");
                return;
            }
            try
            {
                prop.SetValue(state.Settings, boolVal);
                state.Scripts.Output($"{prop.Name} = {boolVal}");
            }
            catch (Exception ex)
            {
                state.Scripts.OutputError("Set failed: " + ex.Message);
            }
        }

        static void CmdGet(TrackerState state, string args)
        {
            if (state?.Scripts == null) return;
            var key = args?.Trim();
            if (string.IsNullOrEmpty(key))
            {
                state.Scripts.Output("Per-state settings:");
                foreach (var k in SessionSettingsKeys)
                {
                    var p = typeof(SessionSettings).GetProperty(k);
                    var v = p?.GetValue(state.Settings);
                    state.Scripts.Output($"  {k} = {v}");
                }
                return;
            }
            var prop = ResolveSessionSettingsProperty(state, key);
            if (prop == null) return;
            try
            {
                var v = prop.GetValue(state.Settings);
                state.Scripts.Output($"{prop.Name} = {v}");
            }
            catch (Exception ex)
            {
                state.Scripts.OutputError("Get failed: " + ex.Message);
            }
        }

        static PropertyInfo ResolveSessionSettingsProperty(TrackerState state, string key)
        {
            var match = SessionSettingsKeys.FirstOrDefault(
                k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
            if (match == null)
            {
                state.Scripts.OutputError($"Unknown setting: {key}");
                state.Scripts.Output("Available: " + string.Join(", ", SessionSettingsKeys));
                return null;
            }
            return typeof(SessionSettings).GetProperty(match);
        }
    }
}
