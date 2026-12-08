using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rodaje.AiMedia;
using Rodaje.App.Services;
using Rodaje.App.Services.Crashes;
using Rodaje.App.Services.Settings;
using Rodaje.App.Shell;
using Rodaje.App.Views.Inspector;

namespace Rodaje.App.Views.Library;

internal sealed partial class LibraryView
{
    private static Grid AiMediaColumns(params FrameworkElement[] controls)
    {
        var row = new Grid { ColumnSpacing = 10 };
        for (int i = 0; i < controls.Length; i++)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            controls[i].HorizontalAlignment = HorizontalAlignment.Stretch;
            Grid.SetColumn(controls[i], i);
            row.Children.Add(controls[i]);
        }
        return row;
    }

    private static string[] ProviderModels(AppSettings settings, bool custom, bool video) => AiMediaProviders.Models(
        custom ? (video ? settings.AiMediaCustomVideoModels : settings.AiMediaCustomImageModels) :
            (video ? settings.AiMediaFalVideoModels ?? AiMediaProviders.Video : settings.AiMediaFalImageModels ?? AiMediaProviders.Image),
        fal: !custom);

    private async Task ShowAiMediaSettingsAsync(EditorServices services, XamlRoot root)
    {
        EditorSession session = services.Session;
        AppSettings settings = services.Settings.Current;
        string title = GenerationText("SettingsTitle");
        bool windows = OperatingSystem.IsWindows();
        using var active = new CancellationTokenSource();
        try
        {
            var provider = new ComboBox { Header = GenerationText("Provider") };
            provider.Items.Add("fal.ai");
            provider.Items.Add(GenerationText("CustomProvider"));
            provider.SelectedIndex = settings.AiMediaPreferredProvider == AiMediaProviders.Custom ? 1 : 0;
            var type = new TextBox { Header = GenerationText("ProviderType"), IsReadOnly = true };
            var url = new TextBox { Header = GenerationText("CustomUrl"), MaxLength = 512, PlaceholderText = GenerationText("CustomUrlPlaceholder") };
            var images = new TextBox { Header = GenerationText("ImageModels"), MaxLength = 3300 };
            var videos = new TextBox { Header = GenerationText("VideoModels"), MaxLength = 3300 };
            var input = new PasswordBox
            {
                Header = GenerationText("ApiKey"),
                MaxLength = FalCredential.MaxLength,
                PlaceholderText = GenerationText("EnterAnyKey"),
                PasswordRevealMode = PasswordRevealMode.Hidden,
            };
            var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
            var testResult = new TextBlock { TextWrapping = TextWrapping.Wrap };
            var test = new Button { Content = GenerationText("TestProvider") };
            var body = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    AiMediaColumns(provider, url, type),
                    new TextBlock { Text = GenerationText("ModelListHelp"), TextWrapping = TextWrapping.Wrap },
                    images, videos, status, input, test, testResult,
                },
            };
            var dialog = new ContentDialog
            {
                XamlRoot = root,
                Title = title,
                Content = new ScrollViewer { Content = body, MaxHeight = 470 },
                PrimaryButtonText = GenerationText("SaveProvider"),
                CloseButtonText = GenerationText("Close"),
                DefaultButton = ContentDialogButton.Close,
            };
            bool testing = false;
            bool loading = false;
            bool Custom() => provider.SelectedIndex == 1;
            string ProviderId() => Custom() ? AiMediaProviders.Custom : AiMediaProviders.Fal;
            Uri? ConfigUrl() => Custom() ? AiMediaProviders.BaseUrl(url.Text) : null;
            string CredentialTarget() => ConfigUrl() is Uri value ? AiMediaProviders.CredentialTarget(value) : FalCredential.Target;
            bool ValidList(string value) => value.Split([',', '\r', '\n'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .All(id => AiMediaProviders.IsModel(id, fal: !Custom()));
            string[] AllModels() => [.. AiMediaProviders.Models(images.Text, !Custom()), .. AiMediaProviders.Models(videos.Text, !Custom())];
            bool Valid() => (!Custom() || (windows && ConfigUrl() is not null)) &&
                ValidList(images.Text) && ValidList(videos.Text) && AllModels().Length > 0 &&
                (string.IsNullOrEmpty(input.Password) || FalCredential.Normalize(input.Password) is not null);

            void Refresh()
            {
                if (loading || active.IsCancellationRequested) return;
                try
                {
                    bool targetExists = !Custom() || ConfigUrl() is not null;
                    bool saved = targetExists && FalCredential.Read(CredentialTarget()) is not null;
                    string? configured = targetExists ? AiMediaProviders.Key(ProviderId(), ConfigUrl()) : null;
                    status.Text = GenerationText(!Valid() ? "SetupInvalid" : saved ? "SavedKey" :
                        configured is not null ? "EnvironmentKey" : "NoKey");
                    test.IsEnabled = !testing && Valid() &&
                        (FalCredential.Normalize(input.Password) is not null || configured is not null);
                    dialog.SecondaryButtonText = saved ? GenerationText("RemoveKey") : "";
                    dialog.IsSecondaryButtonEnabled = !testing;
                    dialog.IsPrimaryButtonEnabled = !testing && Valid();
                }
                catch (Win32Exception)
                {
                    status.Text = GenerationText("CredentialUnavailable");
                    test.IsEnabled = false;
                    dialog.IsPrimaryButtonEnabled = false;
                    dialog.IsSecondaryButtonEnabled = false;
                }
            }

            void LoadProvider()
            {
                loading = true;
                bool custom = Custom();
                type.Text = custom ? GenerationText("CompatibleType") : GenerationText("FalType");
                url.Text = custom ? settings.AiMediaCustomUrl ?? "" : "";
                url.IsEnabled = custom && windows;
                images.Text = string.Join(", ", ProviderModels(settings, custom, false));
                videos.Text = string.Join(", ", ProviderModels(settings, custom, true));
                input.Password = "";
                input.IsEnabled = windows;
                loading = false;
                testResult.Text = "";
                Refresh();
            }

            async Task TestAsync()
            {
                if (testing || !Valid()) return;
                try
                {
                    string id = ProviderId();
                    Uri? destination = ConfigUrl();
                    string? key = FalCredential.Normalize(input.Password) ?? AiMediaProviders.Key(id, destination);
                    if (key is null) return;

                    testing = true;
                    body.IsHitTestVisible = false;
                    provider.IsEnabled = url.IsEnabled = images.IsEnabled = videos.IsEnabled = input.IsEnabled = false;
                    testResult.Text = GenerationText("TestingProvider");
                    Refresh();
                    string answer = await AiMediaProviders.ProbeAsync(id, destination, key, AllModels(), AiMediaProviders.Client, active.Token);
                    if (!active.IsCancellationRequested) testResult.Text = GenerationText(answer);
                }
                catch (Win32Exception)
                {
                    testResult.Text = GenerationText("CredentialUnavailable");
                }
                finally
                {
                    if (!active.IsCancellationRequested)
                    {
                        testing = false;
                        body.IsHitTestVisible = true;
                        provider.IsEnabled = images.IsEnabled = videos.IsEnabled = true;
                        url.IsEnabled = Custom() && windows;
                        input.IsEnabled = windows;
                        Refresh();
                    }
                }
            }

            provider.SelectionChanged += (_, _) => provider.DispatcherQueue.RunAfterEvent(() =>
            {
                if (!active.IsCancellationRequested) LoadProvider();
            });
            void Changed()
            {
                if (loading || testing || active.IsCancellationRequested) return;
                testResult.Text = "";
                Refresh();
            }
            url.TextChanged += (_, _) => url.DispatcherQueue.RunAfterEvent(Changed);
            images.TextChanged += (_, _) => images.DispatcherQueue.RunAfterEvent(Changed);
            videos.TextChanged += (_, _) => videos.DispatcherQueue.RunAfterEvent(Changed);
            input.PasswordChanged += (_, _) => input.DispatcherQueue.RunAfterEvent(Changed);
            test.Click += (_, _) => test.DispatcherQueue.RunAfterEvent(() => UiTask.Run(TestAsync()));
            LoadProvider();
            try
            {
                ContentDialogResult? answer = await DialogGate.ShowAsync(dialog);
                if (answer == ContentDialogResult.Primary && Valid())
                {
                    if (FalCredential.Normalize(input.Password) is { } key) FalCredential.Save(key, CredentialTarget());
                    settings.AiMediaPreferredProvider = ProviderId();
                    string imageList = string.Join(", ", AiMediaProviders.Models(images.Text, !Custom()));
                    string videoList = string.Join(", ", AiMediaProviders.Models(videos.Text, !Custom()));
                    if (Custom())
                    {
                        settings.AiMediaCustomUrl = ConfigUrl()!.AbsoluteUri;
                        settings.AiMediaCustomImageModels = imageList;
                        settings.AiMediaCustomVideoModels = videoList;
                    }
                    else
                    {
                        settings.AiMediaFalImageModels = imageList;
                        settings.AiMediaFalVideoModels = videoList;
                    }
                    services.Settings.Save();
                    session.Notify(NotificationSeverity.Success, title, GenerationText("ProviderSaved"));
                }
                else if (answer == ContentDialogResult.Secondary && windows && (!Custom() || ConfigUrl() is not null))
                {
                    FalCredential.Remove(CredentialTarget());
                    session.Notify(NotificationSeverity.Success, title, GenerationText("KeyRemoved"));
                }
            }
            finally
            {
                active.Cancel();
                input.Password = "";
            }
        }
        catch (Win32Exception)
        {
            session.Notify(NotificationSeverity.Error, title, GenerationText("CredentialUnavailable"));
        }
    }
}
