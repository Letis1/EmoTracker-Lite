using EmoTracker.Core;
using System.Collections.Generic;
using System.Collections.ObjectModel;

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

    public class ArrayPanel : LayoutItem
    {
        readonly ObservableCollection<LayoutItem> mChildren = [];

        public IEnumerable<LayoutItem> Children
        {
            get { return mChildren; }
        }

        public override void Dispose()
        {
            DisposeCollection(mChildren);
            mChildren.Clear();

            base.Dispose();
        }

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

            mChildren.Clear();
            foreach (LayoutItem child in children)
                mChildren.Add(child);
        }

        public override IEnumerable<LayoutItem> EnumerateChildren()
        {
            return mChildren;
        }
    }
}
