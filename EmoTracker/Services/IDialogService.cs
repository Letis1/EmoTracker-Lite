using System.Threading.Tasks;

namespace EmoTracker.Services
{
    public interface IDialogService
    {
        bool? ShowYesNoCancel(string title, string message);
        bool ShowYesNo(string title, string message, bool defaultYes = true);
        void ShowOK(string title, string message);
        string OpenFile(string filter, string initialDirectory);
        string SaveFile(string filter, string initialDirectory);

        System.Threading.Tasks.Task<bool?> ShowYesNoCancelAsync(string title, string message);
        System.Threading.Tasks.Task<bool> ShowYesNoAsync(string title, string message, bool defaultYes = true);
        System.Threading.Tasks.Task ShowOKAsync(string title, string message);
        System.Threading.Tasks.Task<string> OpenFileAsync(string filter, string initialDirectory);
        System.Threading.Tasks.Task<string> SaveFileAsync(string filter, string initialDirectory);
    }
}
