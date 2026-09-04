using Avalonia.Input;

namespace EmoTracker.Services
{
    public interface IWindowService
    {
        double MainWindowWidth { get; set; }
        double MainWindowHeight { get; set; }

        void FocusMainWindow();

        void SetCursor(Cursor cursor);

        void OpenFolder(string path);

        void OpenUrl(string url);
    }
}
