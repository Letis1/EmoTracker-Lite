#nullable enable
using EmoTracker.Data.Abstracts;
using EmoTracker.Data.Notes;
using EmoTracker.UI.Requests;
using System.Collections.Generic;
using System.Linq;

namespace EmoTracker.UI.Copies;

public sealed class NoteTakingSiteCopy(NoteTakingSite model) : CopyBase
{
    bool _empty = true;
    IReadOnlyList<NoteCopy> _notes = [];

    public NoteTakingSite Model { get; } = model;

    public IReadOnlyList<NoteCopy> Notes => _notes;

    public bool Empty => _empty;

    public void AddNote()
    {
        TrackerRequests.Submit("Adding a note", Model, () => Model.AddNote(new MarkdownTextWithItemsNote()));
    }

    public void RemoveNote(NoteCopy note)
    {
        TrackerRequests.Submit("Removing a note", note.Model, () => Model.RemoveNote(note.Model));
    }

    internal void Apply(NoteTakingSiteSnapshot snapshot, TrackerCopies copies)
    {
        SetList(ref _notes, [.. snapshot.Notes.Select(copies.Note)], nameof(Notes));
        Set(ref _empty, snapshot.Notes.Count == 0, nameof(Empty));
    }
}

public sealed class NoteCopy(Note model) : CopyBase
{
    string? _itemCaptureLayout;
    IReadOnlyList<ITrackableItem>? _items;
    string? _markdownSource;
    bool _markdownSourceEmpty = true;
    bool _markdownSourcePending;
    string? _sentMarkdownSource;

    public Note Model { get; } = model;

    public string? MarkdownSource
    {
        get => _markdownSource;
        set
        {
            if (value == _markdownSource || Model is not MarkdownTextNote note) { return; }

            _markdownSourcePending = true;
            _sentMarkdownSource = value;
            SetMarkdownSource(value);
            TrackerRequests.Submit("Editing a note", Model, () => note.MarkdownSource = value);
        }
    }

    public bool MarkdownSourceEmpty => _markdownSourceEmpty;

    public IReadOnlyList<ITrackableItem>? Items => _items;

    public string? ItemCaptureLayout => _itemCaptureLayout;

    public void AddItem(ITrackableItem item)
    {
        TrackerRequests.Submit("Adding a note item", Model,
            () => (Model as IItemCollection)?.AddItem(item));
    }

    public void RemoveItem(ITrackableItem item)
    {
        TrackerRequests.Submit("Removing a note item", Model,
            () => (Model as IItemCollection)?.RemoveItem(item));
    }

    internal void Apply(NoteSnapshot snapshot)
    {
        // Typing keeps sending text, so batches can carry older text until the model reports the latest sent value.
        if (_markdownSourcePending && snapshot.MarkdownSource == _sentMarkdownSource)
        {
            _markdownSourcePending = false;
        }

        if (!_markdownSourcePending)
        {
            SetMarkdownSource(snapshot.MarkdownSource);
        }

        Set(ref _itemCaptureLayout, snapshot.ItemCaptureLayout, nameof(ItemCaptureLayout));
        if (_items != null && snapshot.Items != null && _items.SequenceEqual(snapshot.Items)) { return; }

        Set(ref _items, snapshot.Items, nameof(Items));
    }

    void SetMarkdownSource(string? value)
    {
        Set(ref _markdownSource, value, nameof(MarkdownSource));
        Set(ref _markdownSourceEmpty, string.IsNullOrWhiteSpace(value), nameof(MarkdownSourceEmpty));
    }
}
