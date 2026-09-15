#nullable enable annotations
using Avalonia.Controls;
using EmoTracker.Data;
using EmoTracker.Data.Locations;
using System;
using System.Windows.Input;

namespace EmoTracker.UI
{
    public partial class CapturableItemControl : UserControl, TrackableItemControl.IClickHandler
    {
        public CapturableItemControl()
        {
            mProgressCmd = new LeftClickCommand(this);
            mClearCmd = new ClearItemSlotCommand(this);
            InitializeComponent();

            TrackableItemControl.SetClickHandler(CaptureLayoutControl, this);
        }

        #region --- TrackableItemControl.IClickHandler ---

        bool TrackableItemControl.IClickHandler.OnLeftClick(ITrackableItem item)
        {
            SelectItemCommand.Execute(item);
            return true;
        }

        bool TrackableItemControl.IClickHandler.OnRightClick(ITrackableItem item)
        {
            return true;
        }

        #endregion

        #region --- Commands ---

        Section? HostSection => (DataContext as SectionCopy)?.Model ?? DataContext as Section;

        public ICommand SelectItemCommand => mProgressCmd;

        public ICommand ClearItemCommand => mClearCmd;

        private class LeftClickCommand : ICommand
        {
            private readonly CapturableItemControl mHost;

            public LeftClickCommand(CapturableItemControl host)
            {
                mHost = host;
            }

            public event EventHandler? CanExecuteChanged;

            public void NotifyCanExecuteChanged()
            {
                CanExecuteChanged?.Invoke(this, EventArgs.Empty);
            }

            public bool CanExecute(object? parameter) => true;

            public void Execute(object? parameter)
            {
                Section? section = mHost.HostSection;
                IItemCollection? itemCollection = mHost.DataContext as IItemCollection;

                if (section != null)
                {
                    ITrackableItem? item = parameter as ITrackableItem;
                    section.CapturedItem = item;

                    if (item != null && TrackerCopies.SettingsFor(section.OwnerState)?.PinLocationsOnItemCapture == true)
                        section.Owner.Pinned = true;

                    mHost.PopupInstance.IsOpen = false;
                }
                else if (itemCollection != null)
                {
                    ITrackableItem? item = parameter as ITrackableItem;
                    if (item != null)
                    {
                        itemCollection.AddItem(item);
                        mHost.PopupInstance.IsOpen = false;
                    }
                }
                else
                {
                    mHost.PopupInstance.IsOpen = false;
                }
            }
        }

        private class ClearItemSlotCommand : ICommand
        {
            private readonly CapturableItemControl mHost;

            public ClearItemSlotCommand(CapturableItemControl host)
            {
                mHost = host;
            }

            public event EventHandler? CanExecuteChanged;

            public void NotifyCanExecuteChanged()
            {
                CanExecuteChanged?.Invoke(this, EventArgs.Empty);
            }

            public bool CanExecute(object? parameter) =>
                mHost.HostSection != null;

            public void Execute(object? parameter)
            {
                Section? section = mHost.HostSection;
                if (section != null)
                {
                    section.CapturedItem = null;
                }
            }
        }

        private readonly LeftClickCommand mProgressCmd;
        private readonly ClearItemSlotCommand mClearCmd;

        #endregion
    }
}
