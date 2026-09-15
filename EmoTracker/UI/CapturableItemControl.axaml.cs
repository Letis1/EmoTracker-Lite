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

        static void CaptureInto(Section section, ITrackableItem? item)
        {
            using (new LocationDatabase.SuspendRefreshScope(section.OwnerState?.Locations))
            {
                section.CapturedItem = item;
                if (item != null && section.OwnerState?.Settings.PinLocationsOnItemCapture == true)
                {
                    section.Owner.Pinned = true;
                }
            }
        }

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
                NoteCopy? note = mHost.DataContext as NoteCopy;

                if (section != null)
                {
                    ITrackableItem? item = parameter as ITrackableItem;
                    string description = item == null ? "Clearing a captured item" : "Capturing an item";
                    TrackerRequests.Submit(description, section, () => CaptureInto(section, item));
                    mHost.PopupInstance.IsOpen = false;
                }
                else if (note != null)
                {
                    ITrackableItem? item = parameter as ITrackableItem;
                    if (item != null)
                    {
                        note.AddItem(item);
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
                    TrackerRequests.Submit("Clearing a captured item", section, () => section.CapturedItem = null);
                }
            }
        }

        private readonly LeftClickCommand mProgressCmd;
        private readonly ClearItemSlotCommand mClearCmd;

        #endregion
    }
}
