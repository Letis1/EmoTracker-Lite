using EmoTracker.Core;
using EmoTracker.Data.AutoTracking;
using EmoTracker.Data.Items;
using EmoTracker.Data.Layout;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Notes;
using EmoTracker.Data.Scripting;
using System;
using System.Collections.Generic;

namespace EmoTracker.Data.Sessions
{
    public sealed partial class TrackerState : ObservableObject
    {
        readonly Guid mId = Guid.NewGuid();
        string mName;

        public Guid Id => mId;

        public string Name
        {
            get => mName;
            set { SetProperty(ref mName, value); }
        }

        PackageInstance mPackageInstance;

        public PackageInstance PackageInstance
        {
            get => mPackageInstance;
            internal set { SetProperty(ref mPackageInstance, value); }
        }

        public ScriptManager Scripts { get; }


        public ItemDatabase Items { get; }

        public LocationDatabase Locations { get; }

        public MapDatabase Maps { get; }

        public LayoutManager Layouts { get; }

        public SessionSettings Settings { get; }

        public NoteTakingSite NoteTakingSite { get; } = new NoteTakingSite();

        public AutoTracker AutoTracker { get; }

        bool mIsDirty;
        public bool IsDirty
        {
            get => mIsDirty;
            internal set { SetProperty(ref mIsDirty, value); }
        }

        public void MarkDirty() { IsDirty = true; }

        public void MarkClean() { IsDirty = false; }

        public TrackerState(string name = null)
        {
            mName = name;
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

        public TrackerState(
            string name,
            ScriptManager scripts,
            ItemDatabase items,
            LocationDatabase locations,
            MapDatabase maps,
            LayoutManager layouts)
        {
            mName = name;
            Scripts = scripts ?? new ScriptManager();
            Scripts.OwnerState = this;
            Items = items ?? new ItemDatabase();
            Locations = locations ?? new LocationDatabase();
            Maps = maps ?? new MapDatabase();
            Layouts = layouts ?? new LayoutManager();

            mAdoptedCollaborators =
                scripts != null || items != null
                || locations != null || maps != null || layouts != null;

            Settings = new SessionSettings();
            Settings.OwnerState = this;
            ApplicationSettings.Instance.SeedIntoSession(Settings);

            AutoTracker = new AutoTracker(this);
            WireCatalogStateBackRefs();
        }

        readonly bool mAdoptedCollaborators;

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
            if (!mAdoptedCollaborators)
                Scripts?.Dispose();
            NoteTakingSite.Dispose();
            base.Dispose();
        }
    }
}
