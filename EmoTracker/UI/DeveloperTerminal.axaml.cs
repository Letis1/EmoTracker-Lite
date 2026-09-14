using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Threading;
using EmoTracker.Data;
using EmoTracker.Data.Sessions;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Text;

namespace EmoTracker.UI
{
    public partial class DeveloperTerminal : Window
    {
        TrackerState mBoundState;

        static readonly List<string> sInputHistory = new();
        static string sDraft = "";
        static readonly IReadOnlyList<TerminalCommand> sCommands = BuildCommands();
        int mHistoryIndex = -1;

        public DeveloperTerminal()
        {
            InitializeComponent();
            Opened += OnOpened;
            Closed += OnClosed;

            var scroller = this.FindControl<ScrollViewer>("ScrollbackScroller");
            var text = this.FindControl<Avalonia.Controls.SelectableTextBlock>("ScrollbackText");
            if (scroller != null && text != null)
            {
                scroller.PropertyChanged += (_, ev) =>
                {
                    if (ev.Property == ScrollViewer.ViewportProperty)
                    {
                        text.MinHeight = System.Math.Max(0, scroller.Viewport.Height - 2);
                    }
                };

                scroller.ScrollChanged += OnScrollbackScrollChanged;
            }
        }

        void OnOpened(object sender, EventArgs e)
        {
            BindToState(ApplicationModel.Instance?.PrimaryState);
            this.FindControl<TextBox>("InputField")?.Focus();
        }

        void OnClosed(object sender, EventArgs e)
        {
            UnbindCurrentState();
        }

        void BindToState(TrackerState state)
        {
            if (ReferenceEquals(state, mBoundState)) return;

            UnbindCurrentState();
            mBoundState = state;

            RenderScrollback();

            if (state?.Scripts?.LogOutput is INotifyCollectionChanged ncc)
                ncc.CollectionChanged += OnLogOutputChanged;

            var input = this.FindControl<TextBox>("InputField");
            if (input != null)
            {
                input.Text = sDraft;
                input.CaretIndex = input.Text.Length;
            }

            UpdateStatePickerLabel();
            mAutoScrollSticky = true;
            ScrollToEnd();
        }

        void UnbindCurrentState()
        {
            var input = this.FindControl<TextBox>("InputField");
            if (input != null)
                sDraft = input.Text ?? "";
            if (mBoundState?.Scripts?.LogOutput is INotifyCollectionChanged ncc)
                ncc.CollectionChanged -= OnLogOutputChanged;
        }

        void UpdateStatePickerLabel()
        {
            var label = this.FindControl<TextBlock>("StatePickerLabel");
            if (label == null) return;
            label.Text = mBoundState == null
                ? "(no state)"
                : (mBoundState.Name ?? "(unnamed)");
        }

        static IReadOnlyList<TerminalCommand> BuildCommands()
        {
            var commands = new List<TerminalCommand>
            {
                new TerminalCommand
                {
                    Name = "clear",
                    Description = "Clear the terminal scrollback for the bound state.",
                    Execute = (s, _) => s?.Scripts.ClearLogCommand?.Execute(null),
                },
                new TerminalCommand
                {
                    Name = "help",
                    Description = "List every available slash command.",
                    Execute = (s, _) =>
                    {
                        if (s?.Scripts == null) return;
                        s.Scripts.Output("Available slash commands:");
                        foreach (var cmd in sCommands.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase))
                        {
                            var desc = string.IsNullOrEmpty(cmd.Description) ? "" : "  — " + cmd.Description;
                            s.Scripts.Output($"  /{cmd.Name}{desc}");
                        }
                        s.Scripts.Output("Anything that doesn't start with '/' is evaluated as a Lua statement.");
                    },
                },
                new TerminalCommand
                {
                    Name = "echo",
                    Description = "Write the argument text directly to the scrollback.",
                    Execute = (s, args) => s?.Scripts.Output(args ?? ""),
                },
                new TerminalCommand
                {
                    Name = "history",
                    Description = "Print the input history (most recent last).",
                    Execute = (s, _) =>
                    {
                        if (s?.Scripts == null) return;
                        if (sInputHistory.Count == 0)
                        {
                            s.Scripts.Output("(no history)");
                            return;
                        }
                        int pad = sInputHistory.Count.ToString().Length;
                        for (int i = 0; i < sInputHistory.Count; ++i)
                        {
                            var idx = (i + 1).ToString().PadLeft(pad);
                            s.Scripts.Output($"  {idx}  {sInputHistory[i]}");
                        }
                    },
                },
            };
            LuaTerminalCommands.AddTo(commands);
            PackTerminalCommands.AddTo(commands);
            return commands;
        }

        bool mAutoScrollSticky = true;

        const double AutoScrollBottomThreshold = 4.0;

        void OnLogOutputChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            Dispatcher.UIThread.Post(() =>
            {
                RenderScrollback();
                if (mAutoScrollSticky)
                    ScrollToEnd();
            });
        }

        void OnScrollbackScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (sender is not ScrollViewer scroll) return;
            if (e.OffsetDelta.Y == 0 && e.ExtentDelta.Y != 0) return;

            double maxScroll = System.Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height);
            mAutoScrollSticky = scroll.Offset.Y >= maxScroll - AutoScrollBottomThreshold;
        }

        void RenderScrollback()
        {
            var tb = this.FindControl<Avalonia.Controls.SelectableTextBlock>("ScrollbackText");
            if (tb == null) return;
            tb.Inlines = null;

            var lines = mBoundState?.Scripts?.LogOutput;
            if (lines == null) return;

            var inlines = new Avalonia.Controls.Documents.InlineCollection();
            foreach (var line in lines)
            {
                var run = new Avalonia.Controls.Documents.Run(line.Text ?? "");
                if (!string.IsNullOrEmpty(line.Color))
                {
                    try
                    {
                        run.Foreground = Avalonia.Media.SolidColorBrush.Parse(line.Color);
                    }
                    catch
                    {
                    }
                }
                inlines.Add(run);
                inlines.Add(new Avalonia.Controls.Documents.LineBreak());
            }
            tb.Inlines = inlines;
        }

        void ScrollToEnd()
        {
            var scroll = this.FindControl<ScrollViewer>("ScrollbackScroller");
            if (scroll == null) return;

            scroll.UpdateLayout();

            double maxScroll = System.Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height);
            scroll.Offset = new Vector(scroll.Offset.X, maxScroll);
        }

        void OnInputKeyDown(object sender, KeyEventArgs e)
        {
            var input = sender as TextBox;
            if (input == null) return;

            bool acOpen = mAutoCompletePopupOpen;
            switch (e.Key)
            {
                case Key.Enter:
                    if (acOpen && mAutoCompleteSelectedIndex >= 0)
                    {
                        AcceptAutoComplete(input, submitOnAccept: true);
                        e.Handled = true;
                        return;
                    }
                    SubmitInput(input);
                    e.Handled = true;
                    break;

                case Key.Tab:
                    if (acOpen)
                    {
                        AcceptAutoComplete(input, submitOnAccept: false);
                        e.Handled = true;
                    }
                    break;

                case Key.Escape:
                    if (acOpen)
                    {
                        CloseAutoComplete();
                        e.Handled = true;
                    }
                    break;

                case Key.Up:
                    if (acOpen)
                    {
                        MoveAutoCompleteSelection(-1);
                        e.Handled = true;
                    }
                    else
                    {
                        NavigateHistory(input, -1);
                        e.Handled = true;
                    }
                    break;

                case Key.Down:
                    if (acOpen)
                    {
                        MoveAutoCompleteSelection(+1);
                        e.Handled = true;
                    }
                    else
                    {
                        NavigateHistory(input, +1);
                        e.Handled = true;
                    }
                    break;

                case Key.L when e.KeyModifiers.HasFlag(KeyModifiers.Control):
                    mBoundState?.Scripts?.ClearLogCommand?.Execute(null);
                    e.Handled = true;
                    break;
            }
        }

        bool mAutoCompletePopupOpen;
        int mAutoCompleteSelectedIndex = -1;
        readonly System.Collections.Generic.List<TerminalCommand> mAutoCompleteCandidates = new();

        void OnInputTextChanged(object sender, TextChangedEventArgs e)
        {
            var input = sender as TextBox;
            if (input == null) return;
            RefreshAutoComplete(input);
        }

        void RefreshAutoComplete(TextBox input)
        {
            var text = input.Text ?? "";
            if (!text.StartsWith("/") || text.Contains(' ') || mBoundState == null)
            {
                CloseAutoComplete();
                return;
            }

            string prefix = text.Substring(1);

            var seen = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            mAutoCompleteCandidates.Clear();
            {
                var cmds = sCommands;
                foreach (var cmd in cmds)
                {
                    if (cmd?.Name == null) continue;
                    if (!seen.Add(cmd.Name)) continue;
                    if (prefix.Length == 0 ||
                        cmd.Name.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
                    {
                        mAutoCompleteCandidates.Add(cmd);
                    }
                }
            }
            mAutoCompleteCandidates.Sort((a, b) =>
                System.StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));

            if (mAutoCompleteCandidates.Count == 0)
            {
                CloseAutoComplete();
                return;
            }

            mAutoCompleteSelectedIndex = 0;
            RenderAutoCompleteItems();
            OpenAutoComplete();
        }

        void RenderAutoCompleteItems()
        {
            var host = this.FindControl<ItemsControl>("SlashCompleteItems");
            if (host == null) return;

            var rows = new System.Collections.Generic.List<Control>();
            Control selectedRow = null;
            for (int i = 0; i < mAutoCompleteCandidates.Count; ++i)
            {
                var row = BuildAutoCompleteRow(mAutoCompleteCandidates[i], i);
                if (i == mAutoCompleteSelectedIndex) selectedRow = row;
                rows.Add(row);
            }
            host.ItemsSource = rows;

            if (selectedRow != null)
            {
                Dispatcher.UIThread.Post(() => selectedRow.BringIntoView());
            }
        }

        static readonly IBrush AutoCompleteRowBgSelected =
            new SolidColorBrush(Color.FromRgb(0x2D, 0x2D, 0x2D));
        static readonly IBrush AutoCompleteRowBgHover =
            new SolidColorBrush(Color.FromRgb(0x35, 0x35, 0x35));
        static readonly IBrush AutoCompleteRowBgIdle =
            new SolidColorBrush(Color.FromArgb(0, 0, 0, 0));

        Border BuildAutoCompleteRow(TerminalCommand cmd, int index)
        {
            bool isSelected = index == mAutoCompleteSelectedIndex;

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1, GridUnitType.Star)));

            var nameTb = new TextBlock
            {
                Text = "/" + cmd.Name,
                FontFamily = new FontFamily("Cascadia Mono,Consolas,Menlo,monospace"),
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(0x4F, 0xC1, 0xFF)),
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                MinWidth = 100,
            };
            Grid.SetColumn(nameTb, 0);
            grid.Children.Add(nameTb);

            if (!string.IsNullOrEmpty(cmd.Description))
            {
                var descTb = new TextBlock
                {
                    Text = cmd.Description,
                    FontSize = 11,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x90, 0x90, 0x90)),
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                    Margin = new Thickness(12, 0, 0, 0),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                };
                Grid.SetColumn(descTb, 1);
                grid.Children.Add(descTb);
            }

            var row = new Border
            {
                Padding = new Thickness(10, 5, 10, 5),
                Background = isSelected ? AutoCompleteRowBgSelected : AutoCompleteRowBgIdle,
                Cursor = new Cursor(StandardCursorType.Hand),
                Child = grid,
            };

            int capturedIndex = index;

            row.PointerEntered += (_, __) =>
            {
                if (capturedIndex != mAutoCompleteSelectedIndex)
                    row.Background = AutoCompleteRowBgHover;
            };
            row.PointerExited += (_, __) =>
            {
                if (capturedIndex != mAutoCompleteSelectedIndex)
                    row.Background = AutoCompleteRowBgIdle;
            };

            row.PointerReleased += (_, ev) =>
            {
                if (ev.InitialPressMouseButton != MouseButton.Left) return;
                mAutoCompleteSelectedIndex = capturedIndex;
                var input = this.FindControl<TextBox>("InputField");
                if (input != null) AcceptAutoComplete(input, submitOnAccept: false);
            };

            return row;
        }

        void OpenAutoComplete()
        {
            var popup = this.FindControl<Avalonia.Controls.Primitives.Popup>("SlashCompletePopup");
            if (popup == null) return;
            popup.IsOpen = true;
            mAutoCompletePopupOpen = true;
        }

        void CloseAutoComplete()
        {
            var popup = this.FindControl<Avalonia.Controls.Primitives.Popup>("SlashCompletePopup");
            if (popup != null) popup.IsOpen = false;
            mAutoCompletePopupOpen = false;
            mAutoCompleteSelectedIndex = -1;
            mAutoCompleteCandidates.Clear();
        }

        void MoveAutoCompleteSelection(int delta)
        {
            if (mAutoCompleteCandidates.Count == 0) return;
            mAutoCompleteSelectedIndex =
                (mAutoCompleteSelectedIndex + delta + mAutoCompleteCandidates.Count) %
                mAutoCompleteCandidates.Count;
            RenderAutoCompleteItems();
        }

        void AcceptAutoComplete(TextBox input, bool submitOnAccept)
        {
            if (mAutoCompleteSelectedIndex < 0 ||
                mAutoCompleteSelectedIndex >= mAutoCompleteCandidates.Count) return;
            var cmd = mAutoCompleteCandidates[mAutoCompleteSelectedIndex];
            string completion = "/" + cmd.Name + " ";
            input.Text = completion;
            input.CaretIndex = completion.Length;
            CloseAutoComplete();

            if (submitOnAccept)
            {
                SubmitInput(input);
            }
            else
            {
                input.Focus();
            }
        }

        void SubmitInput(TextBox input)
        {
            var text = input.Text ?? "";
            if (string.IsNullOrWhiteSpace(text))
            {
                mBoundState?.Scripts?.OutputRaw("");
                return;
            }

            if (sInputHistory.Count == 0 ||
                !string.Equals(sInputHistory[^1], text, StringComparison.Ordinal))
            {
                sInputHistory.Add(text);
            }
            mHistoryIndex = -1;
            sDraft = "";

            mBoundState?.Scripts?.OutputRaw("❯ " + text, "DeepSkyBlue");

            input.Text = "";

            if (text.StartsWith("/"))
            {
                ExecuteSlashCommand(text.Substring(1));
            }
            else
            {
                ExecuteLuaStatement(text);
            }
        }

        void ExecuteSlashCommand(string commandLine)
        {
            string name;
            string args;
            int sp = commandLine.IndexOfAny(new[] { ' ', '\t' });
            if (sp < 0) { name = commandLine; args = ""; }
            else { name = commandLine.Substring(0, sp); args = commandLine.Substring(sp + 1); }

            if (mBoundState == null)
            {
                mBoundState?.Scripts?.OutputError("No state bound; cannot dispatch slash command.");
                return;
            }

            {
                var cmds = sCommands;
                foreach (var cmd in cmds)
                {
                    if (string.Equals(cmd.Name, name, StringComparison.OrdinalIgnoreCase))
                    {
                        try
                        {
                            cmd.Execute?.Invoke(mBoundState, args);
                        }
                        catch (Exception ex)
                        {
                            mBoundState.Scripts?.OutputError(
                                $"Slash command /{name} threw: {ex.Message}");
                        }
                        return;
                    }
                }
            }

            mBoundState.Scripts?.OutputError(
                $"Unknown slash command: /{name}. Type /help for a list.");
        }

        void ExecuteLuaStatement(string text)
        {
            if (mBoundState?.Scripts == null)
            {
                mBoundState?.Scripts?.OutputError("No state bound; cannot execute Lua.");
                return;
            }

            try
            {
                object[] result = null;
                bool ranAsExpression = false;
                try
                {
                    result = mBoundState.Scripts.ExecuteLuaString("return " + text);
                    ranAsExpression = true;
                }
                catch
                {
                }

                if (!ranAsExpression)
                {
                    result = mBoundState.Scripts.ExecuteLuaString(text);
                }

                if (result != null && result.Length > 0)
                {
                    foreach (var r in result)
                        mBoundState.Scripts.Output(FormatLuaValue(r));
                }
            }
            catch (Exception ex)
            {
                mBoundState.Scripts.OutputError(ex.Message);
            }
        }

        static string FormatLuaValue(object v)
        {
            if (v == null) return "nil";
            if (v is bool b) return b ? "true" : "false";
            if (v is string s) return "\"" + s + "\"";
            return v.ToString();
        }

        void NavigateHistory(TextBox input, int direction)
        {
            var hist = sInputHistory;
            if (hist.Count == 0) return;

            if (mHistoryIndex == -1)
            {
                sDraft = input.Text ?? "";
            }

            int newIdx;
            if (mHistoryIndex == -1)
            {
                if (direction > 0) return;
                newIdx = hist.Count - 1;
            }
            else
            {
                newIdx = mHistoryIndex + direction;
                if (newIdx < 0) newIdx = 0;
                if (newIdx >= hist.Count) newIdx = -1;
            }

            mHistoryIndex = newIdx;
            input.Text = newIdx == -1 ? sDraft : hist[newIdx];
            input.CaretIndex = input.Text.Length;
        }

        void OnCopyAllClicked(object sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (mBoundState?.Scripts?.LogOutput == null) return;
            var sb = new StringBuilder();
            foreach (var line in mBoundState.Scripts.LogOutput)
                sb.AppendLine(line.Text ?? "");
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard != null)
                _ = clipboard.SetTextAsync(sb.ToString());
        }

        void OnClearClicked(object sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            mBoundState?.Scripts?.ClearLogCommand?.Execute(null);
        }

        void OnStatePickerClicked(object sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            var popup = this.FindControl<Popup>("StatePickerPopup");
            var items = this.FindControl<ItemsControl>("StatePickerItems");
            if (popup == null || items == null) return;

            var entries = new List<Control>();
            var pi = ApplicationModel.Instance.ActivePackageInstance;
            if (pi != null)
            {
                entries.Add(new TextBlock
                {
                    Text = pi.GamePackage?.DisplayName ?? "(no pack)",
                    Foreground = new SolidColorBrush(Color.FromRgb(0x88, 0x88, 0x88)),
                    FontSize = 11,
                    Padding = new Thickness(10, 6, 10, 2),
                });

                if (pi.State != null)
                    entries.Add(BuildStatePickerEntry(pi.State, popup));
            }
            items.ItemsSource = entries;

            popup.IsOpen = !popup.IsOpen;
        }

        Border BuildStatePickerEntry(TrackerState state, Popup popup)
        {
            bool isBound = ReferenceEquals(state, mBoundState);

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1, GridUnitType.Star)));
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

            var dot = new TextBlock
            {
                Text = "●",
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xB4, 0x54)),
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0),
                IsVisible = state.IsDirty,
            };
            Grid.SetColumn(dot, 0);
            grid.Children.Add(dot);

            var name = new TextBlock
            {
                Text = state.Name ?? "(unnamed)",
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(0xCC, 0xCC, 0xCC)),
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                MinWidth = 160,
            };
            Grid.SetColumn(name, 1);
            grid.Children.Add(name);

            if (isBound)
            {
                var check = new TextBlock
                {
                    Text = "✓",
                    FontSize = 12,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x4F, 0xC1, 0xFF)),
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                    Margin = new Thickness(8, 0, 0, 0),
                };
                Grid.SetColumn(check, 2);
                grid.Children.Add(check);
            }

            var entry = new Border
            {
                Padding = new Thickness(18, 6, 10, 6),
                Background = isBound
                    ? new SolidColorBrush(Color.FromRgb(0x2D, 0x2D, 0x2D))
                    : new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)),
                Cursor = new Cursor(StandardCursorType.Hand),
                Child = grid,
            };
            entry.PointerEntered += (_, __) =>
            {
                if (!isBound) entry.Background = new SolidColorBrush(Color.FromRgb(0x35, 0x35, 0x35));
            };
            entry.PointerExited += (_, __) =>
            {
                if (!isBound) entry.Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0));
            };

            var capturedState = state;
            entry.PointerReleased += (_, ev) =>
            {
                if (ev.InitialPressMouseButton != MouseButton.Left) return;
                BindToState(capturedState);
                popup.IsOpen = false;
                this.FindControl<TextBox>("InputField")?.Focus();
            };

            return entry;
        }
    }
}
