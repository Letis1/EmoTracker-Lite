using EmoTracker.Data.Abstracts;
using EmoTracker.Data.Media;
using EmoTracker.Data.Sessions;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Data.Items;

public abstract class ItemBase : ModelTypeBase, ITrackableItem
{
    public string Name
    {
        get;
        set => SetProperty(ref field, value);
    }

    public string BadgeText
    {
        get;
        set => SetProperty(ref field, value);
    }

    public string BadgeTextColor
    {
        get;
        set => SetProperty(ref field, value);
    } = "WhiteSmoke";

    public bool Capturable
    {
        get;
        set => SetProperty(ref field, value);
    } = true;

    public bool MaskInput
    {
        get;
        set => SetProperty(ref field, value);
    }

    public bool IgnoreUserInput
    {
        get;
        set => SetProperty(ref field, value);
    }

    public string[] PhoneticSubstitutes
    {
        get;
        set => SetProperty(ref field, value);
    }

    public ImageReference Icon
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                NotifyPropertyChanged("PotentialIcon");
                InvalidateAccessibility();
            }
        }
    }

    public string DisabledImageFilterSpec
    {
        get
        {
            return field != null
                ? (field)
                : OwnerState?.DisabledImageFilterSpec
                  ?? ActiveSession.Primary?.DisabledImageFilterSpec
                  ?? "grayscale, dim";
        }
        set
        {
            if (!EqualityComparer<string>.Default.Equals(field, value))
            {
                NotifyPropertyChanging();
                field = value;
                NotifyPropertyChanged();
            }
        }
    }

    public ImageReference PotentialIcon
    {
        get => field ?? Icon;
        set
        {
            field = value;
            NotifyPropertyChanged();
        }
    }

    public void InvalidateAccessibility()
    {
        var locDb = OwnerState?.Locations;
        locDb?.RefreshAccessibility();
    }

    public abstract void OnLeftClick();
    public abstract void OnRightClick();

    public abstract uint ProvidesCode(string code);
    public abstract bool CanProvideCode(string code);
    public abstract void AdvanceToCode(string code = null);

    public virtual IEnumerable<string> GetAllProvidedCodes()
    {
        return null;
    }

    public void ReindexProvidedCodes()
    {
        var itemDb = OwnerState?.Items;
        itemDb?.ReindexItem(this);
    }

    #region --- Serialization ---

    protected virtual bool Save(JObject data)
    {
        return false;
    }

    protected virtual bool Load(JObject data)
    {
        return true;
    }

    bool ITrackableItem.Save(JObject data)
    {
        return Save(data);
    }

    bool ITrackableItem.Load(JObject data)
    {
        return Load(data);
    }

    #endregion
}
