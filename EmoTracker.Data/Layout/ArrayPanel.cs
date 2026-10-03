using System.Collections.Generic;

namespace EmoTracker.Data.Layout
{
    public enum Orientation
    {
        Vertical,
        Horizontal
    }

    public enum PanelStyle
    {
        Stack,
        Wrap
    };

    public class ArrayPanel : LayoutPanel
    {
        Orientation _orientation = Orientation.Vertical;
        public Orientation Orientation
        {
            get => _orientation;
            set => SetProperty(ref _orientation, value);
        }

        PanelStyle _style = PanelStyle.Stack;
        public PanelStyle Style
        {
            get => _style;
            set => SetProperty(ref _style, value);
        }

        internal void InitializePack(Orientation orientation, PanelStyle style, IEnumerable<LayoutItem> children)
        {
            _orientation = orientation;
            _style = style;
            InitializePack(children);
        }
    }
}
