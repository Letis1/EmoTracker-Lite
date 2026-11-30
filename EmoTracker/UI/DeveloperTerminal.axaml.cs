using EmoTracker.Data.Sessions;
using EmoTracker.UI.Copies;
using EmoTracker.UI.Requests;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace EmoTracker.UI;

public partial class DeveloperTerminal : Window
{
    TrackerState _boundState;
    ScriptLogCopy _boundLog;

    static readonly List<string> InputHistory = [];
    static string _draft = "";
    static readonly IReadOnlyList<TerminalCommand> Commands = BuildCommands();
    int _historyIndex = -1;

    public DeveloperTerminal()
    {
        InitializeComponent();
        Opened += OnOpened;
        Closed += OnClosed;

        var scroller = this.FindControl<ScrollViewer>("ScrollbackScroller");
        var text = this.FindControl<SelectableTextBlock>("ScrollbackText");
        if (scroller != null && text != null)
        {
            scroller.PropertyChanged += (_, ev) =>
            {
                if (ev.Property == ScrollViewer.ViewportProperty)
                {
                    text.MinHeight = Math.Max(0, scroller.Viewport.Height - 2);
                }
            };

            scroller.ScrollChanged += OnScrollbackScrollChanged;
        }
    }

    void OnOpened(object sender, EventArgs e)
    {
        ApplicationModel.Instance.PropertyChanged += OnApplicationModelPropertyChanged;
        BindToState(ApplicationModel.Instance.PrimaryState);
        this.FindControl<TextBox>("InputField")?.Focus();
    }

    void OnClosed(object sender, EventArgs e)
    {
        ApplicationModel.Instance.PropertyChanged -= OnApplicationModelPropertyChanged;
        UnbindCurrentState();
    }

    void OnApplicationModelPropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ApplicationModel.PrimaryState))
        {
            Dispatcher.UIThread.Post(() => BindToState(ApplicationModel.Instance.PrimaryState));
        }
    }

    void BindToState(TrackerState state)
    {
        if (ReferenceEquals(state, _boundState)) { return; }

        UnbindCurrentState();
        _boundState = state;
        _boundLog = TrackerCopies.ScriptLogFor(state);

        RenderScrollback();

        if (_boundLog?.Lines is INotifyCollectionChanged ncc)
        {
            ncc.CollectionChanged += OnLogOutputChanged;
        }

        var input = this.FindControl<TextBox>("InputField");
        if (input != null)
        {
            input.Text = _draft;
            input.CaretIndex = input.Text.Length;
        }

        _autoScrollSticky = true;
        ScrollToEnd();
    }

    void UnbindCurrentState()
    {
        var input = this.FindControl<TextBox>("InputField");
        if (input != null)
        {
            _draft = input.Text ?? "";
        }

        if (_boundLog?.Lines is INotifyCollectionChanged ncc)
        {
            ncc.CollectionChanged -= OnLogOutputChanged;
        }
    }

    static IReadOnlyList<TerminalCommand> BuildCommands()
    {
        var commands = new List<TerminalCommand>
        {
            new TerminalCommand
            {
                Name = "clear",
                Description = "Clear the terminal scrollback for the bound state.",
                Execute = (s, _) => TrackerCopies.ScriptLogFor(s)?.RequestClear(),
            },
            new TerminalCommand
            {
                Name = "help",
                Description = "List every available slash command.",
                Execute = (s, _) =>
                {
                    if (s?.Scripts == null) { return; }

                    s.Scripts.Output("Available slash commands:");
                    foreach (var cmd in Commands.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase))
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
                    if (s?.Scripts == null) { return; }

                    if (InputHistory.Count == 0)
                    {
                        s.Scripts.Output("(no history)");
                        return;
                    }

                    var pad = InputHistory.Count.ToString().Length;
                    for (var i = 0; i < InputHistory.Count; ++i)
                    {
                        var idx = (i + 1).ToString().PadLeft(pad);
                        s.Scripts.Output($"  {idx}  {InputHistory[i]}");
                    }
                },
            },
        };
        LuaTerminalCommands.AddTo(commands);
        PackTerminalCommands.AddTo(commands);
        return commands;
    }

    bool _autoScrollSticky = true;

    const double AutoScrollBottomThreshold = 4.0;

    void OnLogOutputChanged(object sender, NotifyCollectionChangedEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            RenderScrollback();
            if (_autoScrollSticky)
            {
                ScrollToEnd();
            }
        });
    }

    void OnScrollbackScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (sender is not ScrollViewer scroll) { return; }

        if (e.OffsetDelta.Y == 0 && e.ExtentDelta.Y != 0) { return; }

        var maxScroll = Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height);
        _autoScrollSticky = scroll.Offset.Y >= maxScroll - AutoScrollBottomThreshold;
    }

    void RenderScrollback()
    {
        var tb = this.FindControl<SelectableTextBlock>("ScrollbackText");
        if (tb == null) { return; }

        tb.Inlines = null;

        var lines = _boundLog?.Lines;
        if (lines == null) { return; }

        var inlines = new InlineCollection();
        foreach (var line in lines)
        {
            var run = new Run(line.Text ?? "");
            if (!string.IsNullOrEmpty(line.Color))
            {
                try
                {
                    run.Foreground = SolidColorBrush.Parse(line.Color);
                }
                catch
                {
                }
            }

            inlines.Add(run);
            inlines.Add(new LineBreak());
        }

        tb.Inlines = inlines;
    }

    void ScrollToEnd()
    {
        var scroll = this.FindControl<ScrollViewer>("ScrollbackScroller");
        if (scroll == null) { return; }

        scroll.UpdateLayout();

        var maxScroll = Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height);
        scroll.Offset = new Vector(scroll.Offset.X, maxScroll);
    }

    void OnInputKeyDown(object sender, KeyEventArgs e)
    {
        var input = sender as TextBox;
        if (input == null) { return; }

        var acOpen = _autoCompletePopupOpen;
        switch (e.Key)
        {
            case Key.Enter:
                if (acOpen && _autoCompleteSelectedIndex >= 0)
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
                _boundLog?.RequestClear();
                e.Handled = true;
                break;
        }
    }

    bool _autoCompletePopupOpen;
    int _autoCompleteSelectedIndex = -1;
    readonly List<TerminalCommand> _autoCompleteCandidates = [];

    void OnInputTextChanged(object sender, TextChangedEventArgs e)
    {
        var input = sender as TextBox;
        if (input == null) { return; }

        RefreshAutoComplete(input);
    }

    void RefreshAutoComplete(TextBox input)
    {
        var text = input.Text ?? "";
        if (!text.StartsWith("/") || text.Contains(' ') || _boundState == null)
        {
            CloseAutoComplete();
            return;
        }

        var prefix = text.Substring(1);

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        _autoCompleteCandidates.Clear();
        {
            var cmds = Commands;
            foreach (var cmd in cmds)
            {
                if (cmd?.Name == null) { continue; }

                if (!seen.Add(cmd.Name)) { continue; }

                if (prefix.Length == 0 ||
                    cmd.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    _autoCompleteCandidates.Add(cmd);
                }
            }
        }
        _autoCompleteCandidates.Sort((a, b) =>
            StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));

        if (_autoCompleteCandidates.Count == 0)
        {
            CloseAutoComplete();
            return;
        }

        _autoCompleteSelectedIndex = 0;
        RenderAutoCompleteItems();
        OpenAutoComplete();
    }

    void RenderAutoCompleteItems()
    {
        var host = this.FindControl<ItemsControl>("SlashCompleteItems");
        if (host == null) { return; }

        var rows = new List<Control>();
        Control selectedRow = null;
        for (var i = 0; i < _autoCompleteCandidates.Count; ++i)
        {
            var row = BuildAutoCompleteRow(_autoCompleteCandidates[i], i);
            if (i == _autoCompleteSelectedIndex)
            {
                selectedRow = row;
            }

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
        var isSelected = index == _autoCompleteSelectedIndex;

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1, GridUnitType.Star)));

        var nameTb = new TextBlock
        {
            Text = "/" + cmd.Name,
            FontFamily = new FontFamily("Cascadia Mono,Consolas,Menlo,monospace"),
            FontSize = 12,
            Foreground = new SolidColorBrush(Color.FromRgb(0x4F, 0xC1, 0xFF)),
            VerticalAlignment = VerticalAlignment.Center,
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
                VerticalAlignment = VerticalAlignment.Center,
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

        var capturedIndex = index;

        row.PointerEntered += (_, __) =>
        {
            if (capturedIndex != _autoCompleteSelectedIndex)
            {
                row.Background = AutoCompleteRowBgHover;
            }
        };
        row.PointerExited += (_, __) =>
        {
            if (capturedIndex != _autoCompleteSelectedIndex)
            {
                row.Background = AutoCompleteRowBgIdle;
            }
        };

        row.PointerReleased += (_, ev) =>
        {
            if (ev.InitialPressMouseButton != MouseButton.Left) { return; }

            _autoCompleteSelectedIndex = capturedIndex;
            var input = this.FindControl<TextBox>("InputField");
            if (input != null)
            {
                AcceptAutoComplete(input, submitOnAccept: false);
            }
        };

        return row;
    }

    void OpenAutoComplete()
    {
        var popup = this.FindControl<Popup>("SlashCompletePopup");
        if (popup == null) { return; }

        popup.IsOpen = true;
        _autoCompletePopupOpen = true;
    }

    void CloseAutoComplete()
    {
        var popup = this.FindControl<Popup>("SlashCompletePopup");
        popup?.IsOpen = false;

        _autoCompletePopupOpen = false;
        _autoCompleteSelectedIndex = -1;
        _autoCompleteCandidates.Clear();
    }

    void MoveAutoCompleteSelection(int delta)
    {
        if (_autoCompleteCandidates.Count == 0) { return; }

        _autoCompleteSelectedIndex =
            (_autoCompleteSelectedIndex + delta + _autoCompleteCandidates.Count) %
            _autoCompleteCandidates.Count;
        RenderAutoCompleteItems();
    }

    void AcceptAutoComplete(TextBox input, bool submitOnAccept)
    {
        if (_autoCompleteSelectedIndex < 0 ||
            _autoCompleteSelectedIndex >= _autoCompleteCandidates.Count)
        {
            return;
        }

        var cmd = _autoCompleteCandidates[_autoCompleteSelectedIndex];
        var completion = "/" + cmd.Name + " ";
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
        if (!string.IsNullOrWhiteSpace(text))
        {
            if (InputHistory.Count == 0 ||
                !string.Equals(InputHistory[^1], text, StringComparison.Ordinal))
            {
                InputHistory.Add(text);
            }

            _historyIndex = -1;
            _draft = "";
            input.Text = "";
        }

        var state = _boundState;
        if (state == null) { return; }

        var description = text.StartsWith("/") ? $"Running {text.Split(' ')[0]}" : "Running Lua";
        TrackerRequests.Submit(description, state, () => RunInput(state, text));
    }

    static void RunInput(TrackerState state, string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            state.Scripts.OutputRaw("");
            return;
        }

        state.Scripts.OutputRaw("❯ " + text, "DeepSkyBlue");
        if (text.StartsWith("/"))
        {
            ExecuteSlashCommand(state, text.Substring(1));
        }
        else
        {
            ExecuteLuaStatement(state, text);
        }
    }

    static void ExecuteSlashCommand(TrackerState state, string commandLine)
    {
        string name;
        string args;
        var sp = commandLine.IndexOfAny([' ', '\t']);
        if (sp < 0)
        {
            name = commandLine;
            args = "";
        }
        else
        {
            name = commandLine.Substring(0, sp);
            args = commandLine.Substring(sp + 1);
        }

        {
            var cmds = Commands;
            foreach (var cmd in cmds)
            {
                if (string.Equals(cmd.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        cmd.Execute?.Invoke(state, args);
                    }
                    catch (Exception ex)
                    {
                        state.Scripts.OutputError(
                            $"Slash command /{name} threw: {ex.Message}");
                    }

                    return;
                }
            }
        }

        state.Scripts.OutputError(
            $"Unknown slash command: /{name}. Type /help for a list.");
    }

    static void ExecuteLuaStatement(TrackerState state, string text)
    {
        try
        {
            object[] result = null;
            var ranAsExpression = false;
            try
            {
                result = state.Scripts.ExecuteLuaString("return " + text);
                ranAsExpression = true;
            }
            catch
            {
            }

            if (!ranAsExpression)
            {
                result = state.Scripts.ExecuteLuaString(text);
            }

            if (result != null && result.Length > 0)
            {
                foreach (var r in result)
                {
                    state.Scripts.Output(FormatLuaValue(r));
                }
            }
        }
        catch (Exception ex)
        {
            state.Scripts.OutputError(ex.Message);
        }
    }

    static string FormatLuaValue(object v)
    {
        if (v == null) { return "nil"; }

        if (v is bool b)
        {
            return b ? "true" : "false";
        }

        return v is string s ? "\"" + s + "\"" : v.ToString();
    }

    void NavigateHistory(TextBox input, int direction)
    {
        var hist = InputHistory;
        if (hist.Count == 0) { return; }

        if (_historyIndex == -1)
        {
            _draft = input.Text ?? "";
        }

        int newIdx;
        if (_historyIndex == -1)
        {
            if (direction > 0) { return; }

            newIdx = hist.Count - 1;
        }
        else
        {
            newIdx = _historyIndex + direction;
            if (newIdx < 0)
            {
                newIdx = 0;
            }

            if (newIdx >= hist.Count)
            {
                newIdx = -1;
            }
        }

        _historyIndex = newIdx;
        input.Text = newIdx == -1 ? _draft : hist[newIdx];
        input.CaretIndex = input.Text?.Length ?? 0;
    }

    void OnCopyAllClicked(object sender, RoutedEventArgs e)
    {
        if (_boundLog == null) { return; }

        var sb = new StringBuilder();
        foreach (var line in _boundLog.Lines)
        {
            sb.AppendLine(line.Text ?? "");
        }

        var clipboard = GetTopLevel(this)?.Clipboard;
        if (clipboard != null)
        {
            _ = clipboard.SetTextAsync(sb.ToString());
        }
    }

    void OnClearClicked(object sender, RoutedEventArgs e)
    {
        _boundLog?.RequestClear();
    }
}
