using EmoTracker.Core;
using System.Collections.Generic;

namespace EmoTracker.Data.Layout
{
    public class ScrollPanel : Container
    {
        public enum ScrollBarVisibility
        {
            Disabled = 0,
            Auto = 1,
            Hidden = 2,
            Visible = 3
        }

        private ScrollBarVisibility _horizontalScrollBarVisibility = ScrollBarVisibility.Auto;
        public ScrollBarVisibility HorizontalScrollBarVisibility
        {
            get => _horizontalScrollBarVisibility;
            set => SetProperty(ref _horizontalScrollBarVisibility, value);
        }

        private ScrollBarVisibility _verticalScrollBarVisibility = ScrollBarVisibility.Auto;
        public ScrollBarVisibility VerticalScrollBarVisibility
        {
            get => _verticalScrollBarVisibility;
            set => SetProperty(ref _verticalScrollBarVisibility, value);
        }

        internal void InitializePack(ScrollBarVisibility horizontal, ScrollBarVisibility vertical, IEnumerable<LayoutItem> children)
        {
            base.InitializePack(children);

            _horizontalScrollBarVisibility = horizontal;
            _verticalScrollBarVisibility = vertical;
        }
    }
}
