using EmoTracker.Core;
using System;
using System.Linq;
using System.Xml;

namespace EmoTracker.Data.Notes
{
    public class MarkdownTextNote : Note
    {
        string mMarkdownSource;

        public string MarkdownSource
        {
            get { return mMarkdownSource; }
            set
            {
                if (SetProperty(ref mMarkdownSource, value))
                    NotifyPropertyChanged(nameof(MarkdownSourceEmpty));
            }
        }

        public bool MarkdownSourceEmpty
        {
            get { return string.IsNullOrWhiteSpace(MarkdownSource); }
        }
    }
}
