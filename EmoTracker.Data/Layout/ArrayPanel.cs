using EmoTracker.Core;
using EmoTracker.Data.JSON;
using Newtonsoft.Json.Linq;
using System;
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

    [JsonTypeTags("array")]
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

        protected override bool TryParseInternal(JObject data, IGamePackage package)
        {
            string orientationVal = data.GetValue<string>("orientation");
            _orientation = (!string.IsNullOrEmpty(orientationVal) && string.Equals(orientationVal, "horizontal", StringComparison.OrdinalIgnoreCase))
                ? Orientation.Horizontal
                : Orientation.Vertical;

            string styleVal = data.GetValue<string>("style");
            _style = (!string.IsNullOrEmpty(styleVal) && string.Equals(styleVal, "wrap", StringComparison.OrdinalIgnoreCase))
                ? PanelStyle.Wrap
                : PanelStyle.Stack;

            mChildren.Clear();
            ParseLayoutItemList(data.GetValue<JArray>("content"), mChildren, package);

            return true;
        }

        public override IEnumerable<LayoutItem> EnumerateChildren()
        {
            return mChildren;
        }
    }
}
