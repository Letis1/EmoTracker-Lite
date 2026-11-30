namespace EmoTracker.Data.Notes;

public class MarkdownTextNote : Note
{
    public string MarkdownSource
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                NotifyPropertyChanged(nameof(MarkdownSourceEmpty));
            }
        }
    }

    public bool MarkdownSourceEmpty => string.IsNullOrWhiteSpace(MarkdownSource);
}
