#nullable enable annotations
using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Input;

namespace EmoTracker.UI
{
    public partial class GroupedLocationListControl : UserControl, INotifyPropertyChanged
    {
        public new event PropertyChangedEventHandler? PropertyChanged;

        protected void NotifyPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        public GroupedLocationListControl()
        {
            InitializeComponent();
        }

        private int mScale = 100;

        public int Scale
        {
            get => mScale;
            set => mScale = value;
        }

        private double mScaleMultiplier = 1.0;

        public double ScaleMultiplier
        {
            get => mScaleMultiplier;
            set { mScaleMultiplier = value; NotifyPropertyChanged(); }
        }

        protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
        {
            base.OnPointerWheelChanged(e);

            if (e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta))
            {
                Scale += (int)(e.Delta.Y * 2);
                Scale = Math.Max(50, Math.Min(Scale, 100));
                ScaleMultiplier = Scale / 100.0;
                e.Handled = true;
            }
        }
    }
}
