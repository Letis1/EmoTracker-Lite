#nullable enable
using EmoTracker.Data;
using EmoTracker.UI.Requests;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace EmoTracker.UI.Copies;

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
        TrackerRequests.Submit("Clearing the log", Model, () => Model.ClearLogCommand.Execute(null));
    }

    internal void Add(IEnumerable<ScriptLogLine> lines)
    {
        const int maxLines = 500;
        foreach (var line in lines)
        {
            while (_lines.Count > maxLines)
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
