#nullable enable
using Avalonia;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace EmoTracker.UI;

// Shrinks an element while a pointer presses it, so a click shows before the tracker answers.
public static class PressFeedback
{
    internal const double PRESSED_SCALE = 0.9;

    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<InputElement, bool>("IsEnabled", typeof(PressFeedback));

    static readonly ITransform _pressed = new ImmutableTransform(Matrix.CreateScale(PRESSED_SCALE, PRESSED_SCALE));

    static PressFeedback()
    {
        IsEnabledProperty.Changed.AddClassHandler<InputElement>(OnIsEnabledChanged);
    }

    public static bool GetIsEnabled(InputElement element) => element.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(InputElement element, bool value) => element.SetValue(IsEnabledProperty, value);

    internal static Rect Shrink(Rect box)
    {
        return box.CenterRect(new Rect(0, 0, box.Width * PRESSED_SCALE, box.Height * PRESSED_SCALE));
    }

    static void OnIsEnabledChanged(InputElement element, AvaloniaPropertyChangedEventArgs change)
    {
        if (change.NewValue is true)
        {
            element.AddHandler(
                InputElement.PointerPressedEvent,
                OnPressed,
                RoutingStrategies.Tunnel,
                handledEventsToo: true
            );
            element.AddHandler(
                InputElement.PointerReleasedEvent,
                OnReleased,
                RoutingStrategies.Tunnel,
                handledEventsToo: true
            );
            element.PointerCaptureLost += OnCaptureLost;
            element.PointerExited += OnExited;
        }
        else
        {
            element.RemoveHandler(InputElement.PointerPressedEvent, OnPressed);
            element.RemoveHandler(InputElement.PointerReleasedEvent, OnReleased);
            element.PointerCaptureLost -= OnCaptureLost;
            element.PointerExited -= OnExited;
            SetPressed(element, pressed: false);
        }
    }

    static void OnCaptureLost(object? sender, PointerCaptureLostEventArgs e) => SetPressed(sender, pressed: false);

    static void OnExited(object? sender, PointerEventArgs e) => SetPressed(sender, pressed: false);

    static void OnPressed(object? sender, PointerPressedEventArgs e) => SetPressed(sender, pressed: true);

    static void OnReleased(object? sender, PointerReleasedEventArgs e) => SetPressed(sender, pressed: false);

    static void SetPressed(object? sender, bool pressed)
    {
        if (sender is not InputElement element) { return; }

        element.RenderTransform = pressed && element.IsEffectivelyEnabled ? _pressed : null;
    }
}
