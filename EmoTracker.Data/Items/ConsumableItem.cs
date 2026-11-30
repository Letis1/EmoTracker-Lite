using EmoTracker.Data.JSON;
using EmoTracker.Data.Media;
using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Data.Items;

public class ConsumableItem : ItemBase
{
    ImageReference _emptyIcon;
    ImageReference _fullIcon;
    readonly CodeProvider _codeProvider = new CodeProvider();

    public bool SwapActions
    {
        get;
        set => SetProperty(ref field, value);
    }

    public bool DisplayAsFractionOfMax
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                UpdateBadgeAndIcon();
            }
        }
    }

    public int AcquiredCount
    {
        get;
        set
        {
            var filteredValue = Math.Min(Math.Max(Math.Max(value, ConsumedCount), MinCount), MaxCount);
            if (SetProperty(ref field, filteredValue))
            {
                NotifyPropertyChanged("AvailableCount");
                UpdateBadgeAndIcon();
                var locDb = OwnerState?.Locations;
                locDb?.RefreshAccessibility();
            }
        }
    }

    public int ConsumedCount
    {
        get;
        set
        {
            var filteredValue = Math.Max(Math.Min(value, AvailableCount), 0);
            if (SetProperty(ref field, filteredValue))
            {
                NotifyPropertyChanged("AvailableCount");
                UpdateBadgeAndIcon();
                var locDb = OwnerState?.Locations;
                locDb?.RefreshAccessibility();
            }
        }
    }

    public int AvailableCount => AcquiredCount - ConsumedCount;

    public int CountIncrement
    {
        get;
        set => SetProperty(ref field, value);
    } = 1;

    public int MinCount
    {
        get;
        set
        {
            if (field != value)
            {
                NotifyPropertyChanging();
                field = value;
                AcquiredCount = AcquiredCount;
                ConsumedCount = ConsumedCount;
                UpdateBadgeAndIcon();
                NotifyPropertyChanged();
            }
        }
    }

    public int MaxCount
    {
        get;
        set
        {
            if (field != value)
            {
                NotifyPropertyChanging();
                field = value;
                AcquiredCount = AcquiredCount;
                ConsumedCount = ConsumedCount;
                UpdateBadgeAndIcon();
                NotifyPropertyChanged();
            }
        }
    } = int.MaxValue;

    public override bool CanProvideCode(string code)
    {
        return _codeProvider.ProvidesCode(code);
    }

    public override IEnumerable<string> GetAllProvidedCodes()
    {
        return _codeProvider.ProvidedCodes;
    }

    public override uint ProvidesCode(string code)
    {
        return AvailableCount > 0 && _codeProvider.ProvidesCode(code) ? (uint)AvailableCount : 0;
    }

    public override void AdvanceToCode(string code = null)
    {
        OnLeftClick();
    }

    public override void OnLeftClick()
    {
        if (!SwapActions)
        {
            Increment();
        }
        else
        {
            Decrement();
        }
    }

    public int Increment(int count = 1)
    {
        var newCount = Math.Min(MaxCount, Math.Max(MinCount, AcquiredCount + (CountIncrement * count)));
        AcquiredCount = newCount;
        return newCount;
    }

    public int Decrement(int count = 1)
    {
        var newCount = Math.Min(MaxCount, Math.Max(MinCount, AcquiredCount - (CountIncrement * count)));
        AcquiredCount = newCount;
        return newCount;
    }

    public override void OnRightClick()
    {
        if (!SwapActions)
        {
            Decrement();
        }
        else
        {
            Increment();
        }
    }

    public bool Consume(int quantity = 1)
    {
        if (AvailableCount >= quantity)
        {
            ConsumedCount += quantity;
            return true;
        }

        return false;
    }

    public bool Release(int quantity = 1)
    {
        if (ConsumedCount >= quantity)
        {
            ConsumedCount -= quantity;
            return true;
        }

        return false;
    }

    protected void UpdateBadgeAndIcon()
    {
        if (AvailableCount == 0)
        {
            Icon = AcquiredCount > 0 ? _fullIcon : _emptyIcon;
            BadgeText = null;
        }
        else
        {
            Icon = _fullIcon;
            if (!DisplayAsFractionOfMax)
            {
                BadgeText = AvailableCount.ToString();
            }
            else
            {
                BadgeText = $"{AvailableCount.ToString()}/{MaxCount.ToString()}";
            }
        }

        if (AcquiredCount >= MaxCount)
        {
            BadgeTextColor = "#00ff00";
        }
        else
        {
            BadgeTextColor = "WhiteSmoke";
        }
    }


    internal void InitializePack(
        ImageReference fullIcon,
        ImageReference emptyIcon,
        string codes,
        int maximumQuantity,
        int minimumQuantity,
        int initialQuantity,
        int increment,
        bool swapActions,
        bool displayAsFractionOfMaximum)
    {
        _codeProvider.Clear();
        _codeProvider.AddCodes(codes);
        _fullIcon = fullIcon;
        _emptyIcon = emptyIcon;
        MaxCount = maximumQuantity;
        MinCount = minimumQuantity;
        AcquiredCount = initialQuantity;
        CountIncrement = increment;
        SwapActions = swapActions;
        DisplayAsFractionOfMax = displayAsFractionOfMaximum;
        UpdateBadgeAndIcon();
    }

    protected override bool Save(JObject data)
    {
        data["acquired_count"] = AcquiredCount;
        data["consumed_count"] = ConsumedCount;
        data["max_count"] = MaxCount;
        data["min_count"] = MinCount;

        return true;
    }

    protected override bool Load(JObject data)
    {
        var acquired = data.GetValue<int>("acquired_count", -1);
        var consumed = data.GetValue<int>("consumed_count", -1);

        if (acquired < 0 || consumed < 0) { return false; }

        AcquiredCount = acquired;
        ConsumedCount = consumed;

        MaxCount = data.GetValue<int>("max_count", MaxCount);
        MinCount = data.GetValue<int>("min_count", MinCount);

        return true;
    }
}
