using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rodaje.AiMedia;
using Rodaje.App.Services;
using Rodaje.App.Views.Inspector;
using Rodaje.App.Shell;

namespace Rodaje.App.Views.Library;

internal sealed partial class LibraryView
{
    private async Task ShowAiMediaSettingsAsync(EditorSession session, XamlRoot root)
    {
        string title = GenerationText("SettingsTitle");
        bool windows = OperatingSystem.IsWindows();
        try
        {
            bool saved = FalCredential.Read() is not null;
            bool fromEnvironment = FalCredential.EnvironmentKey() is not null;
            var provider = new ComboBox { Header = GenerationText("Provider") };
            provider.Items.Add("fal.ai");
            provider.SelectedIndex = 0;
            var input = new PasswordBox
            {
                Header = GenerationText("ApiKey"),
                MaxLength = FalCredential.MaxLength,
                PlaceholderText = GenerationText("EnterKey"),
                PasswordRevealMode = PasswordRevealMode.Hidden,
            };
            var panel = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    provider,
                    new TextBlock { Text = GenerationText("ImageModel"), TextWrapping = TextWrapping.Wrap },
                    new TextBlock { Text = GenerationText("VideoModel"), TextWrapping = TextWrapping.Wrap },
                    new TextBlock
                    {
                        Text = GenerationText(saved ? "SavedKey" : fromEnvironment ? "EnvironmentKey" : "NoKey"),
                        TextWrapping = TextWrapping.Wrap,
                    },
                    new TextBlock
                    {
                        Text = GenerationText(windows ? "WindowsStorage" : "EnvironmentStorage"),
                        TextWrapping = TextWrapping.Wrap,
                    },
                },
            };
            if (windows) panel.Children.Add(input);
            var dialog = new ContentDialog
            {
                XamlRoot = root,
                Title = title,
                Content = panel,
                PrimaryButtonText = windows ? GenerationText("SaveKey") : "",
                SecondaryButtonText = saved ? GenerationText("RemoveKey") : "",
                CloseButtonText = GenerationText("Close"),
                IsPrimaryButtonEnabled = false,
                DefaultButton = ContentDialogButton.Close,
            };
            input.PasswordChanged += (_, _) => input.DispatcherQueue.RunAfterEvent(() =>
                dialog.IsPrimaryButtonEnabled = FalCredential.Normalize(input.Password) is not null);
            try
            {
                ContentDialogResult? action = await DialogGate.ShowAsync(dialog);
                if (action == ContentDialogResult.Primary && FalCredential.Normalize(input.Password) is { } key)
                {
                    FalCredential.Save(key);
                    session.Notify(NotificationSeverity.Success, title, GenerationText("KeySaved"));
                }
                else if (action == ContentDialogResult.Secondary && saved)
                {
                    FalCredential.Remove();
                    session.Notify(NotificationSeverity.Success, title,
                        GenerationText(fromEnvironment ? "EnvironmentKey" : "NoKey"));
                }
            }
            finally
            {
                input.Password = "";
            }
        }
        catch (Win32Exception)
        {
            session.Notify(NotificationSeverity.Error, title, GenerationText("CredentialUnavailable"));
        }
    }
}
