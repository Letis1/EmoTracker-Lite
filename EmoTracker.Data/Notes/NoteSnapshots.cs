#nullable enable
using EmoTracker.Data.Abstracts;
using System.Collections.Generic;
using System.Linq;

namespace EmoTracker.Data.Notes;

public sealed record NoteTakingSiteSnapshot(NoteTakingSite Model, IReadOnlyList<Note> Notes)
{
    internal static NoteTakingSiteSnapshot Of(NoteTakingSite site)
    {
        return new NoteTakingSiteSnapshot(site, [.. site.Notes]);
    }
}

public sealed record NoteSnapshot(
    Note Model,
    string? MarkdownSource,
    IReadOnlyList<ITrackableItem>? Items,
    string? ItemCaptureLayout)
{
    internal static NoteSnapshot Of(Note note)
    {
        return new NoteSnapshot(
            note,
            (note as MarkdownTextNote)?.MarkdownSource,
            (note as IItemCollection)?.Items.ToArray(),
            (note as MarkdownTextWithItemsNote)?.ItemCaptureLayout
        );
    }
}
