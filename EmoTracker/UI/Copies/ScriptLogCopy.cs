#nullable enable
using EmoTracker.Core.Services;
using EmoTracker.Data;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace EmoTracker.UI;

public sealed record ScriptLogLine(string? Text, string? Color);

public sealed class ScriptLogCopy
{
    readonly ObservableCollection<ScriptLogLine> _lines = [];

    public ScriptLogCopy(ScriptManager model)
    {
        Model = model;
        Lines = new ReadOnlyObservableCollection<ScriptLogLine>(_lines);
    }

    public ScriptManager Model { get; }

    public ReadOnlyObservableCollection<ScriptLogLine> Lines { get; }

    public void RequestClear()
    {
        TrackerDispatch.Post(() => Model.ClearLogCommand.Execute(null));
    }

    internal void Add(IEnumerable<ScriptLogLine> lines)
    {
        const int MAX_LINES = 500;
        foreach (ScriptLogLine line in lines)
        {
            while (_lines.Count > MAX_LINES)
            {
                _lines.RemoveAt(0);
            }
            _lines.Add(line);
        }
    }

    internal void Clear()
    {
        _lines.Clear();
    }
}
