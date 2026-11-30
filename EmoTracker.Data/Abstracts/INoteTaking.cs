using EmoTracker.Data.Notes;
using System.Collections.Generic;

namespace EmoTracker.Data.Abstracts;

public interface INoteTaking
{
    IEnumerable<Note> Notes { get; }

    bool AddNote(Note note);

    bool RemoveNote(Note note);

    void Clear();
}
