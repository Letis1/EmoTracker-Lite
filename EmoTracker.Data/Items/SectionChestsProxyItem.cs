using EmoTracker.Data.Locations;
using EmoTracker.Data.Sessions;
using System.Collections.Generic;
using System.ComponentModel;

namespace EmoTracker.Data.Items;

public class SectionChestsProxyItem : ItemBase
{
    readonly CodeProvider _codeProvider = new CodeProvider();
    Section _subscribedSection;

    public SectionChestsProxyItem()
    {
    }

    SessionSettings _subscribedSettings;

    void RewireSettingsSubscription()
    {
        _subscribedSettings?.PropertyChanged -= Settings_PropertyChanged;
        _subscribedSettings = null;

        var settings = OwnerState?.Settings;
        if (settings != null)
        {
            settings.PropertyChanged += Settings_PropertyChanged;
            _subscribedSettings = settings;
        }
    }

    void Settings_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SessionSettings.AlwaysAllowClearing))
        {
            RefreshState();
        }
    }

    public Section Section
    {
        get;
        protected set
        {
            if (ReferenceEquals(field, value)) { return; }

            NotifyPropertyChanging();
            _subscribedSection?.PropertyChanged -= Section_PropertyChanged;
            _subscribedSection = null;

            field = value;
            if (value != null)
            {
                value.PropertyChanged += Section_PropertyChanged;
                _subscribedSection = value;
            }

            NotifyPropertyChanged();
            RefreshState();
        }
    }

    void Section_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        RefreshState();
    }

    public uint Count
    {
        get
        {
            var s = Section;
            return s != null ? s.AvailableChestCount : 0;
        }
    }

    bool AllowManipulation
    {
        get
        {
            var s = Section;
            if (s != null && s.Visible)
            {
                var alwaysAllow = OwnerState?.Settings?.AlwaysAllowClearing
                                  ?? ApplicationSettings.Instance.AlwaysAllowClearing;
                if (alwaysAllow || s.AccessibilityLevel != AccessibilityLevel.None) { return true; }
            }

            return false;
        }
    }

    public override void AdvanceToCode(string code = null)
    {
    }

    public override bool CanProvideCode(string code)
    {
        return _codeProvider.ProvidesCode(code);
    }

    public override IEnumerable<string> GetAllProvidedCodes()
    {
        return _codeProvider.ProvidedCodes;
    }

    public override void OnLeftClick()
    {
        var s = Section;
        if (AllowManipulation && s.AvailableChestCount > 0)
        {
            --s.AvailableChestCount;
        }
    }

    public override void OnRightClick()
    {
        var s = Section;
        if (AllowManipulation && s.AvailableChestCount < s.ChestCount)
        {
            ++s.AvailableChestCount;
        }
    }

    public override uint ProvidesCode(string code)
    {
        return CanProvideCode(code) ? Count : 0;
    }

    void RefreshState()
    {
        var s = Section;
        if (s != null)
        {
            BadgeText = Count.ToString();

            if (Count >= s.ChestCount)
            {
                BadgeTextColor = "#00ff00";
            }
            else
            {
                BadgeTextColor = "WhiteSmoke";
            }

            if (Count == 0)
            {
                Icon = AllowManipulation ? s.OpenChestImage : s.UnavailableOpenChestImage;
            }
            else
            {
                Icon = AllowManipulation ? s.ClosedChestImage : s.UnavailableClosedChestImage;
            }
        }
    }

    internal void InitializePack(string codes, Section section)
    {
        _codeProvider.AddCodes(codes);
        Section = section;
        RewireSettingsSubscription();
    }
}
