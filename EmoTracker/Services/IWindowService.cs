using Avalonia.Input;

namespace EmoTracker.Services
{
    public interface IWindowService
    {

        void FocusMainWindow();

        void SetCursor(Cursor cursor);

        void OpenFolder(string path);

        void OpenUrl(string url);
    }
}
