using EmoTracker.Core;
using System.Collections.Generic;

namespace EmoTracker.Data.Layout
{
    public class GroupBox : Container
    {
        private string _header;
        public string Header
        {
            get => _header;
            set => SetProperty(ref _header, value);
        }

        private string _headerBackground = "#212121";
        public string HeaderBackground
        {
            get => _headerBackground;
            set => SetProperty(ref _headerBackground, value);
        }

        LayoutItem mHeaderContent;
        public LayoutItem HeaderContent
        {
            get { return mHeaderContent; }
            set { SetProperty(ref mHeaderContent, value); }
        }

        internal void InitializePack(string header, string headerBackground, LayoutItem headerContent, IEnumerable<LayoutItem> children)
        {
            base.InitializePack(children);

            _header = header;
            _headerBackground = headerBackground;
            mHeaderContent = headerContent;
        }
    }
}
