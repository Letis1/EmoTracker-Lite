using EmoTracker.Core;
using EmoTracker.Data.AutoTracking;
using EmoTracker.Data.Layout;
using EmoTracker.Data.Notes;
using System;

namespace EmoTracker.Data.Sessions;

public sealed partial class TrackerState : ObservableObject
{
    string _name;

    public Guid Id { get; } = Guid.NewGuid();

    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    public PackageInstance PackageInstance
    {
        get;
        internal set => SetProperty(ref field, value);
    }

    public ScriptManager Scripts { get; }


    public ItemDatabase Items { get; }

    public LocationDatabase Locations { get; }

    public MapDatabase Maps { get; }

    public LayoutManager Layouts { get; }

    public SessionSettings Settings { get; }

    public NoteTakingSite NoteTakingSite { get; } = new NoteTakingSite();

    public AutoTracker AutoTracker { get; }

    public bool IsDirty
    {
        get;
        internal set => SetProperty(ref field, value);
    }

    public void MarkDirty()
    {
        IsDirty = true;
    }

    public void MarkClean()
    {
        IsDirty = false;
    }

    public TrackerState(string name = null)
    {
        _name = name;
        Scripts = new ScriptManager();
        Scripts.OwnerState = this;
        Items = new ItemDatabase();
        Locations = new LocationDatabase();
        Maps = new MapDatabase();
        Layouts = new LayoutManager();

        Settings = new SessionSettings();
        Settings.OwnerState = this;

        AutoTracker = new AutoTracker(this);
        WireCatalogStateBackRefs();
    }

    void WireCatalogStateBackRefs()
    {
        Items.State = this;
        Locations.State = this;
        Maps.State = this;
        Layouts.State = this;
        NoteTakingSite.SetOwnerState(this);
    }

    public override void Dispose()
    {
        AutoTracker.Dispose();
        Scripts?.Dispose();
        NoteTakingSite.Dispose();
        base.Dispose();
    }
}
