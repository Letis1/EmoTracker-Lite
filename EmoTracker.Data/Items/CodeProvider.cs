using System.Collections.Generic;

namespace EmoTracker.Data.Items;

public class CodeProvider
{
    readonly HashSet<string> _providedCodes = [];

    public IEnumerable<string> ProvidedCodes => _providedCodes;

    public bool Empty => _providedCodes.Count > 0;

    public void Clear()
    {
        _providedCodes.Clear();
    }

    public void AddCodes(string spec)
    {
        if (string.IsNullOrWhiteSpace(spec)) { return; }

        var codes = spec.Split(',');
        foreach (var rawCode in codes)
        {
            var code = rawCode.Trim().ToLower();
            _providedCodes.Add(code);
        }
    }

    public bool ProvidesCode(string code)
    {
        return !string.IsNullOrWhiteSpace(code) && _providedCodes.Contains(code.Trim().ToLower());
    }
}
