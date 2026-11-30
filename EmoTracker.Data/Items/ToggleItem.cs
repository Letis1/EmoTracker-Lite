using EmoTracker.Data.Abstracts;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Media;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Data.Items;

public class ToggleItem : ItemBase, IConsumingItem
{
    ImageReference _inactiveIcon;
    readonly CodeProvider _codeProvider = new CodeProvider();

    public bool Loop
    {
        get;
        set => SetProperty(ref field, value);
    }

    public string ConsumedCode { get; private set; }

    public ImageReference ActiveIcon
    {
        get;
        set
        {
            field = value;
            UpdateBaseIcon();
        }
    }

    public bool Active
    {
        get;
        set
        {
            var filteredValue = value;

            if (!string.IsNullOrWhiteSpace(ConsumedCode))
            {
                var itemDb = OwnerState?.Items;
                var provider = itemDb?.FindProvidingItemForCode(ConsumedCode) as ConsumableItem;
                if (provider != null)
                {
                    if (!field && value)
                    {
                        if (!provider.Consume())
                        {
                            filteredValue = false;
                        }
                    }
                    else if (field && !value)
                    {
                        if (!provider.Release())
                        {
                            filteredValue = true;
                        }
                    }
                }
            }

            if (SetProperty(ref field, filteredValue))
            {
                UpdateBaseIcon();
            }
        }
    }

    void UpdateBaseIcon()
    {
        PotentialIcon = ActiveIcon;

        if (Active)
        {
            Icon = ActiveIcon;
        }
        else
        {
            Icon = _inactiveIcon;
        }
    }

    public override void OnLeftClick()
    {
        if (Loop)
        {
            Active = !Active;
        }
        else
        {
            Active = true;
        }
    }

    public override void OnRightClick()
    {
        if (Loop)
        {
            Active = !Active;
        }
        else
        {
            Active = false;
        }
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
        ImageReference activeIcon,
        ImageReference inactiveIcon,
        string codes,
        string consumedCode,
        bool loop,
        bool initiallyActive)
    {
        ActiveIcon = activeIcon;
        _inactiveIcon = inactiveIcon;
        Active = initiallyActive;
        UpdateBaseIcon();
        AddProvidedCodes(codes);
        ConsumedCode = consumedCode;
        Loop = loop;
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

    public bool GetPotentialConsumedItem(out string code, out uint count)
    {
        if (!Active && !string.IsNullOrWhiteSpace(ConsumedCode))
        {
            code = ConsumedCode;
            count = 1;
            return true;
        }

        code = null;
        count = 0;
        return false;
    }
}
