namespace EmoTracker.Notifications;

public class MarkdownNotification(int timeout = -1) : Notification(timeout)
{
    public string Markdown
    {
        get;
        set => SetProperty(ref field, value);
    }
}
