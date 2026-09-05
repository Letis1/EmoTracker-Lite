using Avalonia;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Metadata;
using System;

namespace EmoTracker.UI
{
    public sealed class PlatformGestureExtension : MarkupExtension
    {
        public PlatformGestureExtension() { }
        public PlatformGestureExtension(string keys) { Keys = keys; }

        [ConstructorArgument("keys")]
        public string Keys { get; set; } = string.Empty;

        public override object ProvideValue(IServiceProvider serviceProvider)
        {
            var commandModifier = Application.Current?
                .PlatformSettings?
                .HotkeyConfiguration?
                .CommandModifiers
                ?? KeyModifiers.Control;

            string modifierToken = commandModifier == KeyModifiers.Meta ? "Cmd" : "Ctrl";

            string keys = Keys?.Trim() ?? string.Empty;
            if (keys.Length == 0)
                throw new InvalidOperationException(
                    "PlatformGestureExtension requires a Keys value (e.g. \"S\" or \"Shift+S\").");

            return KeyGesture.Parse(modifierToken + "+" + keys);
        }
    }
}
