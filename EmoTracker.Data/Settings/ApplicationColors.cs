using EmoTracker.Core;
using EmoTracker.Data.JSON;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Data.Settings;

public class ApplicationColors : ObservableSingleton<ApplicationColors>
{
    public string AccessibilityColorNone
    {
        get;
        set => SetProperty(ref field, value);
    } = "#ff3030";

    public string AccessibilityColorPartial
    {
        get;
        set => SetProperty(ref field, value);
    } = "DarkOrange";

    public string AccessibilityColorUnlockable
    {
        get;
        set => SetProperty(ref field, value);
    } = "MediumPurple";

    public string AccessibilityColorInspect
    {
        get;
        set => SetProperty(ref field, value);
    } = "CornflowerBlue";

    public string AccessibilityColorSequenceBreak
    {
        get;
        set => SetProperty(ref field, value);
    } = "Yellow";

    public string AccessibilityColorGlitch
    {
        get;
        set => SetProperty(ref field, value);
    } = "#b399c1";

    public string AccessibilityColorNormal
    {
        get;
        set => SetProperty(ref field, value);
    } = "#00ff00";

    public string AccessibilityColorCleared
    {
        get;
        set => SetProperty(ref field, value);
    } = "#333333";


    public string StatusGenericSuccess
    {
        get;
        set => SetProperty(ref field, value);
    } = "#00ff00";

    public string StatusGenericError
    {
        get;
        set => SetProperty(ref field, value);
    } = "#ff0000";

    public string StatusGenericWarning
    {
        get;
        set => SetProperty(ref field, value);
    } = "#ffff00";

    public string StatusGenericActive
    {
        get;
        set => SetProperty(ref field, value);
    } = "#35e0b5";


    public string NotificationMessage
    {
        get;
        set => SetProperty(ref field, value);
    } = "#41a054";

    public string NotificationCelebration
    {
        get;
        set => SetProperty(ref field, value);
    } = "CornflowerBlue";

    public string NotificationWarning
    {
        get;
        set => SetProperty(ref field, value);
    } = "#c09d35";

    public string NotificationError
    {
        get;
        set => SetProperty(ref field, value);
    } = "#c03535";


    public string MapLocationNoteBadgeBackground
    {
        get;
        set => SetProperty(ref field, value);
    } = "#35e0b5";


    public ApplicationColors()
    {
        LoadColors();
    }

    public void ResetColors()
    {
        AccessibilityColorNone = "#ff3030";
        AccessibilityColorPartial = "DarkOrange";
        AccessibilityColorUnlockable = "MediumPurple";
        AccessibilityColorInspect = "CornflowerBlue";
        AccessibilityColorGlitch = "#b399c1";
        AccessibilityColorSequenceBreak = "Yellow";
        AccessibilityColorNormal = "#00ff00";
        AccessibilityColorCleared = "#333333";

        StatusGenericSuccess = "#00ff00";
        StatusGenericWarning = "#ffff00";
        StatusGenericError = "#ff0000";
        StatusGenericActive = "#35e0b5";

        MapLocationNoteBadgeBackground = "#35e0b5";

        NotificationMessage = "#41a054";
        NotificationCelebration = "CornflowerBlue";
        NotificationWarning = "#c09d35";
        NotificationError = "#c03535";
    }

    public void LoadColors()
    {
        ResetColors();

        var path = Path.Combine(UserDirectory.Path, "application_colors.json");
        if (!File.Exists(path)) { return; }

        try
        {
            using var reader = new StreamReader(
                File.OpenRead(Path.Combine(UserDirectory.Path, "application_colors.json"))
            );
            var root = (JObject)JToken.ReadFrom(new JsonTextReader(reader));

            AccessibilityColorNone = root.GetValue("accessibility_none", AccessibilityColorNone);
            AccessibilityColorPartial = root.GetValue("accessibility_partial", AccessibilityColorPartial);
            AccessibilityColorUnlockable = root.GetValue("accessibility_unlockable", AccessibilityColorUnlockable);
            AccessibilityColorInspect = root.GetValue("accessibility_inspect", AccessibilityColorInspect);
            AccessibilityColorSequenceBreak = root.GetValue(
                "accessibility_sequencebreak",
                AccessibilityColorSequenceBreak
            );
            AccessibilityColorNormal = root.GetValue("accessibility_normal", AccessibilityColorNormal);
            AccessibilityColorCleared = root.GetValue("accessibility_cleared", AccessibilityColorCleared);

            StatusGenericActive = root.GetValue("status_generic_active", StatusGenericActive);
            StatusGenericSuccess = root.GetValue("status_generic_success", StatusGenericSuccess);
            StatusGenericWarning = root.GetValue("status_generic_warning", StatusGenericWarning);
            StatusGenericError = root.GetValue("status_generic_error", StatusGenericError);

            MapLocationNoteBadgeBackground = root.GetValue(
                "map_location_has_note_badge_background",
                MapLocationNoteBadgeBackground
            );

            NotificationMessage = root.GetValue("notification_message", NotificationMessage);
            NotificationCelebration = root.GetValue("notification_celebration", NotificationCelebration);
            NotificationWarning = root.GetValue("notification_warning", NotificationWarning);
            NotificationError = root.GetValue("notification_error", NotificationError);
        }
        catch { }
    }
}
