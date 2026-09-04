using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Data.Core.DataModel;
using EmoTracker.Data.Items;
using EmoTracker.Data.Layout;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Scripting;
using System;
using System.Collections.Generic;

namespace EmoTracker.Data.Sessions
{
    public sealed partial class TrackerState : ObservableObject, ITrackerStateContext
    {
        readonly IndexedModelResolver mResolver = new IndexedModelResolver();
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

        IScriptManager ITrackerStateContext.Scripts => Scripts;

        public ItemDatabase Items { get; }

        public LocationDatabase Locations { get; }

        public MapDatabase Maps { get; }

        public LayoutManager Layouts { get; }

        public SessionSettings Settings { get; }

        bool mIsDirty;
        public bool IsDirty
        {
            get => mIsDirty;
            internal set { SetProperty(ref mIsDirty, value); }
        }

        public void MarkDirty() { IsDirty = true; }

        public void MarkClean() { IsDirty = false; }

        internal IndexedModelResolver Resolver => mResolver;

        public void RegisterModel(ModelTypeBase model)
        {
            if (model == null) return;
            mResolver.Register(model);
        }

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

            WireCatalogStateBackRefs();
        }

        readonly bool mAdoptedCollaborators;

        void WireCatalogStateBackRefs()
        {
            Items.State = this;
            Locations.State = this;
            Maps.State = this;
            Layouts.State = this;
        }

        public T Resolve<T>(Guid definitionId) where T : class
        {
            return mResolver.Resolve<T>(definitionId);
        }

        public override void Dispose()
        {
            if (!mAdoptedCollaborators)
                Scripts?.Dispose();
            mResolver.Clear();
            base.Dispose();
        }
    }
}
