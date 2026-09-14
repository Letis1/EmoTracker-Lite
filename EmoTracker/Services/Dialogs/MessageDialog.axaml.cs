using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using System;
using System.Threading.Tasks;

namespace EmoTracker.Services.Dialogs
{
    public enum MessageDialogButtons { Ok, YesNo, YesNoCancel }

    public enum MessageDialogResult { Ok, Yes, No, Cancel }

    public partial class MessageDialog : Window
    {
        private MessageDialogResult _escapeResult = MessageDialogResult.Cancel;

        private MessageDialogResult _enterResult = MessageDialogResult.Ok;

        private static readonly IBrush PrimaryBrush         = new SolidColorBrush(Color.Parse("#35e0b5"));
        private static readonly IBrush PrimaryForegroundBr  = new SolidColorBrush(Color.Parse("#111111"));
        private static readonly IBrush SecondaryBrush       = new SolidColorBrush(Color.Parse("#3a3a3a"));
        private static readonly IBrush SecondaryForegroundBr = new SolidColorBrush(Color.Parse("#e0e0e0"));

        public MessageDialog()
        {
            InitializeComponent();

            KeyDown += OnKeyDown;
        }

        public static Task<MessageDialogResult> ShowAsync(
            Window owner,
            string title,
            string message,
            MessageDialogButtons buttons,
            bool defaultYes = true)
        {
            if (owner == null)
            {
                Serilog.Log.Warning(
                    "[Dialogs] No owner window; suppressing dialog '{Title}'", title);
                return Task.FromResult(MessageDialogResult.Ok);
            }

            var dlg = new MessageDialog
            {
                Title = string.IsNullOrEmpty(title) ? "EmoTracker Lite" : title,
            };
            dlg.TitleText.Text = title ?? string.Empty;
            dlg.MessageText.Text = message ?? string.Empty;
            dlg.BuildButtons(buttons, defaultYes);

            return dlg.ShowDialog<MessageDialogResult>(owner);
        }

        private void BuildButtons(MessageDialogButtons buttons, bool defaultYes)
        {
            switch (buttons)
            {
                case MessageDialogButtons.Ok:
                    AddButton("OK", MessageDialogResult.Ok, primary: true);
                    _escapeResult = MessageDialogResult.Ok;
                    _enterResult  = MessageDialogResult.Ok;
                    break;

                case MessageDialogButtons.YesNo:
                    AddButton("No",  MessageDialogResult.No,  primary: !defaultYes);
                    AddButton("Yes", MessageDialogResult.Yes, primary: defaultYes);
                    _escapeResult = MessageDialogResult.No;
                    _enterResult  = defaultYes ? MessageDialogResult.Yes : MessageDialogResult.No;
                    break;

                case MessageDialogButtons.YesNoCancel:
                    AddButton("Cancel", MessageDialogResult.Cancel, primary: false);
                    AddButton("No",     MessageDialogResult.No,     primary: false);
                    AddButton("Yes",    MessageDialogResult.Yes,    primary: true);
                    _escapeResult = MessageDialogResult.Cancel;
                    _enterResult  = MessageDialogResult.Yes;
                    break;
            }
        }

        private void AddButton(string label, MessageDialogResult result, bool primary)
        {
            var btn = new Button
            {
                Content    = label,
                Padding    = new Thickness(20, 7),
                MinWidth   = 80,
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment   = VerticalAlignment.Center,
                Background = primary ? PrimaryBrush         : SecondaryBrush,
                Foreground = primary ? PrimaryForegroundBr  : SecondaryForegroundBr,
                FontWeight = primary ? FontWeight.SemiBold  : FontWeight.Normal,
            };
            btn.Click += (_, _) => Close(result);

            if (primary)
            {
                Opened += (_, _) =>
                {
                    btn.Focus();
                };
            }

            ButtonRow.Children.Add(btn);
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Close(_escapeResult);
                e.Handled = true;
            }
            else if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None)
            {
                Close(_enterResult);
                e.Handled = true;
            }
        }
    }
}
