#nullable enable
using EmoTracker.Data;
using EmoTracker.Data.Abstracts;
using EmoTracker.Data.Locations;
using EmoTracker.UI.Copies;
using EmoTracker.UI.Requests;
using System;
using System.Windows.Input;
using Avalonia.Controls;

namespace EmoTracker.UI;

public partial class CapturableItemControl : UserControl, TrackableItemControl.IClickHandler
{
    public CapturableItemControl()
    {
        _progressCmd = new LeftClickCommand(this);
        _clearCmd = new ClearItemSlotCommand(this);
        InitializeComponent();

        TrackableItemControl.SetClickHandler(CaptureLayoutControl, this);
    }

    bool TrackableItemControl.IClickHandler.OnLeftClick(ITrackableItem item)
    {
        SelectItemCommand.Execute(item);
        return true;
    }

    bool TrackableItemControl.IClickHandler.OnRightClick(ITrackableItem item)
    {
        return true;
    }

    Section? HostSection => (DataContext as SectionCopy)?.Model ?? DataContext as Section;

    public ICommand SelectItemCommand => _progressCmd;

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

    public ICommand ClearItemCommand => _clearCmd;

    class LeftClickCommand(CapturableItemControl host) : ICommand
    {
        readonly CapturableItemControl _host = host;

        public event EventHandler? CanExecuteChanged;

        public void NotifyCanExecuteChanged()
        {
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }

        public bool CanExecute(object? parameter)
        {
            return true;
        }

        public void Execute(object? parameter)
        {
            var section = _host.HostSection;
            var note = _host.DataContext as NoteCopy;

            if (section != null)
            {
                var item = parameter as ITrackableItem;
                var description = item == null ? "Clearing a captured item" : "Capturing an item";
                TrackerRequests.Submit(description, section, () => CaptureInto(section, item));
                _host.PopupInstance.IsOpen = false;
            }
            else if (note != null)
            {
                var item = parameter as ITrackableItem;
                if (item != null)
                {
                    note.AddItem(item);
                    _host.PopupInstance.IsOpen = false;
                }
            }
            else
            {
                _host.PopupInstance.IsOpen = false;
            }
        }
    }

    class ClearItemSlotCommand(CapturableItemControl host) : ICommand
    {
        readonly CapturableItemControl _host = host;

        public event EventHandler? CanExecuteChanged;

        public void NotifyCanExecuteChanged()
        {
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }

        public bool CanExecute(object? parameter)
        {
            return _host.HostSection != null;
        }

        public void Execute(object? parameter)
        {
            var section = _host.HostSection;
            if (section != null)
            {
                TrackerRequests.Submit("Clearing a captured item", section, () => section.CapturedItem = null);
            }
        }
    }

    readonly LeftClickCommand _progressCmd;
    readonly ClearItemSlotCommand _clearCmd;
}
