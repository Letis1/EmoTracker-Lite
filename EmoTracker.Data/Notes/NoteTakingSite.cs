using EmoTracker.Core;
using EmoTracker.Data.Abstracts;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Sessions;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Data.Notes;

public class NoteTakingSite : ObservableObject, INoteTaking
{
    internal ModelTypeBase Owner { get; set; }

    public void SetOwnerState(TrackerState state)
    {
        OwnerState = state;
    }

    internal TrackerState OwnerState
    {
        get => field ?? Owner?.OwnerState;
        private set;
    }

    readonly ObservableCollection<Note> _notes = [];

    public IEnumerable<Note> Notes => _notes;

    public bool Any => _notes.Count > 0;

    public bool Empty => _notes.Count == 0;

    public bool AddNote(Note note)
    {
        if (!_notes.Contains(note))
        {
            if (note is MarkdownTextWithItemsNote itemNote)
            {
                itemNote.Site = this;
            }

            note.PropertyChanged += Note_PropertyChanged;
            _notes.Add(note);
            OwnerState?.RecordChange(note);
            return true;
        }

        return false;
    }

    public bool RemoveNote(Note note)
    {
        if (_notes.Contains(note))
        {
            Detach(note);
            _notes.Remove(note);
            return true;
        }

        return false;
    }

    public void Clear()
    {
        foreach (var note in _notes)
        {
            Detach(note);
        }

        _notes.Clear();
    }

    void Detach(Note note)
    {
        note.PropertyChanged -= Note_PropertyChanged;
        if (note is MarkdownTextWithItemsNote itemNote && ReferenceEquals(itemNote.Site, this))
        {
            itemNote.Site = null;
        }
    }

    public JArray AsJsonArray()
    {
        try
        {
            JArray notesDataArray = [];
            {
                foreach (var rawNote in Notes)
                {
                    var note = rawNote as MarkdownTextWithItemsNote;
                    if (note != null)
                    {
                        JObject noteData = [];

                        if (!string.IsNullOrWhiteSpace(note.MarkdownSource))
                        {
                            noteData["markdown_source"] = note.MarkdownSource;
                        }

                        JArray itemsArray = [];
                        foreach (var item in note.Items)
                        {
                            try
                            {
                                var persistableItemRef = OwnerState?.Items.GetPersistableItemReference(item);
                                if (!string.IsNullOrWhiteSpace(persistableItemRef))
                                {
                                    itemsArray.Add(JToken.FromObject(persistableItemRef));
                                }
                            }
                            catch
                            {
                            }
                        }

                        if (itemsArray.Count > 0)
                        {
                            noteData["items"] = itemsArray;
                        }

                        notesDataArray.Add(noteData);
                    }
                }
            }

            if (notesDataArray.Count > 0) { return notesDataArray; }
        }
        catch
        {
        }

        return null;
    }

    public bool PopulateWithJsonArray(JArray array)
    {
        try
        {
            Clear();

            if (array != null && array.Count > 0)
            {
                foreach (JObject noteData in array)
                {
                    var note = new MarkdownTextWithItemsNote();
                    note.MarkdownSource = noteData.GetValue<string>("markdown_source");

                    var itemsArray = noteData.GetValue<JArray>("items");
                    if (itemsArray != null)
                    {
                        foreach (string itemRef in itemsArray)
                        {
                            var item = OwnerState?.Items.ResolvePersistableItemReference(itemRef);
                            if (item != null)
                            {
                                note.AddItem(item);
                            }
                        }
                    }

                    AddNote(note);
                }
            }

            return true;
        }
        catch
        {
        }

        return false;
    }

    public NoteTakingSite()
    {
        _notes.CollectionChanged += Notes_CollectionChanged;
    }

    void Notes_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
    {
        NotifyPropertyChanged("Any");
        NotifyPropertyChanged("Empty");
    }

    void Note_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        OwnerState?.RecordChange(sender);
    }

    protected override void NotifyPropertyChanged([CallerMemberName] string propertyName = null)
    {
        OwnerState?.RecordChange(this);
        // A location's copy shows whether it has notes.
        Owner?.OwnerState?.RecordChange(Owner);
        base.NotifyPropertyChanged(propertyName);
    }

    public override void Dispose()
    {
        DisposeCollection(_notes);
    }
}
