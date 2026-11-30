using EmoTracker.Data.Abstracts;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Media;
using EmoTracker.Data.Sessions;
using System.Collections.Generic;
using System.ComponentModel;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Data.Items;

public class ToggleBadgedItem : ItemBase
{
    ImageReference _inactiveIcon;
    readonly CodeProvider _codeProvider = new CodeProvider();
    ITrackableItem _subscribedBaseItem;

    public ToggleBadgedItem()
    {
    }

    public ToggleBadgedItem(TrackerState state)
    {
        OwnerState = state;
    }

    public ITrackableItem BaseItem
    {
        get;
        set
        {
            if (ReferenceEquals(field, value)) { return; }

            NotifyPropertyChanging();
            _subscribedBaseItem?.PropertyChanged -= BaseItem_PropertyChanged;
            _subscribedBaseItem = null;

            field = value;
            if (value != null)
            {
                value.PropertyChanged += BaseItem_PropertyChanged;
                _subscribedBaseItem = value;
            }

            NotifyPropertyChanged();
            UpdateDisplayIcon();
        }
    }

    public ImageReference ActiveIcon
    {
        get;
        set
        {
            field = value;
            UpdateDisplayIcon();
        }
    }

    public bool Active
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                UpdateDisplayIcon();
            }
        }
    }

    void UpdateDisplayIcon()
    {
        var baseItem = BaseItem;
        if (baseItem != null)
        {
            PotentialIcon = LayeredImageReference.FromLayeredImageReferences(baseItem.PotentialIcon, ActiveIcon);
            Icon = LayeredImageReference.FromLayeredImageReferences(baseItem.Icon, Active ? ActiveIcon : _inactiveIcon);
        }
        else
        {
            PotentialIcon = ActiveIcon;
            Icon = Active ? ActiveIcon : _inactiveIcon;
        }
    }

    public override void OnLeftClick()
    {
        var baseItem = BaseItem;
        baseItem?.OnLeftClick();
    }

    public override void OnRightClick()
    {
        Active = !Active;
    }

    public override uint ProvidesCode(string code)
    {
        return Active && CanProvideCode(code) ? 1 : (uint)0;
    }

    public override bool CanProvideCode(string code)
    {
        return _codeProvider.ProvidesCode(code);
    }

    public override IEnumerable<string> GetAllProvidedCodes()
    {
        return _codeProvider.ProvidedCodes;
    }

    public override void AdvanceToCode(string code = null)
    {
        Active = true;
    }

    public void AddProvidedCodes(string spec)
    {
        _codeProvider.AddCodes(spec);
    }

    internal void InitializePack(
        ITrackableItem baseItem,
        ImageReference activeIcon,
        ImageReference inactiveIcon,
        string codes,
        bool initiallyActive)
    {
        BaseItem = baseItem;
        _inactiveIcon = inactiveIcon;
        ActiveIcon = activeIcon;
        Active = initiallyActive;
        AddProvidedCodes(codes);
    }

    protected override bool Save(JObject data)
    {
        data["active"] = Active;
        return true;
    }

    protected override bool Load(JObject data)
    {
        Active = data.GetValue<bool>("active", Active);
        return true;
    }

    void BaseItem_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        UpdateDisplayIcon();
    }
}
