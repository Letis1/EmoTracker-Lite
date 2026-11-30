using EmoTracker.Data.Locations;

namespace EmoTracker.Data.Abstracts;

public interface ICodeProvider
{
    object FindObjectForCode(string code);

    uint ProviderCountForCode(string code, out AccessibilityLevel maxAccessibility);
}
