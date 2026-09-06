using EmoTracker.Data.Media;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace EmoTracker.Data
{
    public interface ITrackableItem : INotifyPropertyChanged, IDisposable
    {
        string Name { get; }

        ImageReference Icon { get; }
        ImageReference PotentialIcon { get; }

        string BadgeText { get; }

        string BadgeTextColor { get; }

        bool Capturable { get; }

        bool IgnoreUserInput { get; }

        void OnLeftClick();
        void OnRightClick();

        uint ProvidesCode(string code);
        bool CanProvideCode(string code);
        void AdvanceToCode(string code = null);

        IEnumerable<string> GetAllProvidedCodes();

        bool Save(JObject itemData);
        bool Load(JObject itemData);
    }
}
