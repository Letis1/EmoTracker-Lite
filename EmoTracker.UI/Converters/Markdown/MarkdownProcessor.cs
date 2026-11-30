namespace EmoTracker.UI.Converters.Markdown;

public class MarkdownProcessor
{
    public static string AsHtml(string markdown)
    {
        return !string.IsNullOrWhiteSpace(markdown) ? Markdig.Markdown.ToHtml(markdown) : null;
    }
}
