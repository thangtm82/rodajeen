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
    private static readonly bool[] AiMediaOutputKinds = [false, true];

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

    private static AiMediaProviderProfile[] MediaProfiles(AppSettings settings) =>
    [
        new(AiMediaProviders.Fal, "fal.ai", AiMediaProviders.Fal, null, null,
            settings.AiMediaFalImageModels ?? AiMediaProviders.Image, settings.AiMediaFalVideoModels ?? AiMediaProviders.Video),
        .. settings.MediaProfiles,
    ];

    private string ProfileName(AiMediaProviderProfile profile) =>
        profile.Name.Length != 0 ? profile.Name : GenerationText("CustomProvider");

    private async Task ShowAiMediaSettingsAsync(EditorServices services, XamlRoot root)
    {
        EditorSession session = services.Session;
        AppSettings settings = services.Settings.Current;
        string title = GenerationText("SettingsTitle");
        bool windows = OperatingSystem.IsWindows();
        using var active = new CancellationTokenSource();
        try
        {
            var profiles = MediaProfiles(settings).ToList();
            var provider = new ComboBox { Header = GenerationText("Provider") };
            foreach (var profile in profiles) provider.Items.Add(ProfileName(profile));
            provider.SelectedIndex = Math.Max(0, profiles.FindIndex(p => p.Id == settings.AiMediaPreferredProvider));
            var add = new Button { Content = GenerationText("AddProvider"), IsEnabled = windows };
            var name = new TextBox { Header = GenerationText("ProviderName"), MaxLength = 80 };
            var type = new ComboBox { Header = GenerationText("ProviderType") };
            var imageUrl = new TextBox { Header = GenerationText("ImageUrl"), MaxLength = 512 };
            var videoUrl = new TextBox { Header = GenerationText("VideoUrl"), MaxLength = 512 };
            var images = new TextBox { Header = GenerationText("ImageModels"), MaxLength = 3300 };
            var videos = new TextBox { Header = GenerationText("VideoModels"), MaxLength = 3300 };
            PasswordBox KeyBox(string label) => new()
            {
                Header = GenerationText(label), MaxLength = FalCredential.MaxLength,
                PlaceholderText = GenerationText("EnterAnyKey"), PasswordRevealMode = PasswordRevealMode.Hidden,
            };
            var imageKey = KeyBox("ImageKey");
            var videoKey = KeyBox("VideoKey");
            var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
            var testResult = new TextBlock { TextWrapping = TextWrapping.Wrap };
            var test = new Button { Content = GenerationText("TestProvider") };
            var removeKey = new Button { Content = GenerationText("RemoveKey") };
            var form = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    AiMediaColumns(provider, add), AiMediaColumns(name, type),
                    new TextBlock { Text = GenerationText("ProfilesHelp"), TextWrapping = TextWrapping.Wrap },
                    imageUrl, images, imageKey, videoUrl, videos, videoKey, status, AiMediaColumns(test, removeKey), testResult,
                },
            };
            var dialog = new ContentDialog
            {
                XamlRoot = root, Title = title,
                Content = new ScrollViewer { Content = form, MaxHeight = 480 },
                PrimaryButtonText = GenerationText("SaveProvider"),
                CloseButtonText = GenerationText("Close"), DefaultButton = ContentDialogButton.Close,
            };
            bool loading = false;
            bool testing = false;
            AiMediaProviderProfile Selected() => profiles[Math.Max(0, provider.SelectedIndex)];
            bool BuiltIn() => Selected().Id == AiMediaProviders.Fal;
            string TypeId() => BuiltIn() ? AiMediaProviders.Fal : type.SelectedIndex == 1 ? AiMediaProviders.Gemini : AiMediaProviders.Custom;
            string Data(bool video) => (video ? videos : images).Text;
            string[] Models(bool video) => AiMediaProviders.Models(Data(video), BuiltIn());
            Uri? Url(bool video)
            {
                string raw = (video ? videoUrl : imageUrl).Text;
                if (TypeId() == AiMediaProviders.Gemini && string.IsNullOrWhiteSpace(raw))
                    raw = "https://generativelanguage.googleapis.com/v1beta";
                return AiMediaProviders.Endpoint(raw, TypeId());
            }
            string? Target(bool video) => BuiltIn() ? FalCredential.Target :
                Url(video) is { } u && !AiMediaProviders.NoKey(u) ? AiMediaProviders.ProfileTarget(Selected().Id, u) : null;
            string? Typed(bool video) => FalCredential.Normalize((video ? videoKey : imageKey).Password);
            string? Credential(bool video) => BuiltIn() ? Typed(false) ?? FalCredential.GetKey() :
                Url(video) is { } u ? AiMediaProviders.NoKey(u) ? "" : Typed(video) ??
                    (Url(!video) == u && Models(!video).Length > 0 ? Typed(!video) : null) ??
                    AiMediaProviders.ProfileKey(Selected().Id, u) : null;
            bool ValidOutput(bool video)
            {
                var pieces = Data(video).Split([',', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                return pieces.Length == 0 || ((BuiltIn() || Url(video) is not null) &&
                    pieces.Distinct(StringComparer.Ordinal).Count() <= 20 && pieces.All(m =>
                        TypeId() == AiMediaProviders.Gemini ? AiMediaProviders.GeminiModel(m) : AiMediaProviders.IsModel(m, BuiltIn())));
            }
            bool ValidPassword(PasswordBox box, bool video) => box.Password.Length == 0 || (Target(video) is not null &&
                (BuiltIn() || Models(video).Length > 0) && FalCredential.Normalize(box.Password) is not null);
            bool Valid() => (BuiltIn() || (windows && !string.IsNullOrWhiteSpace(name.Text) &&
                    !profiles.Any(p => p.Id != Selected().Id && string.Equals(ProfileName(p), name.Text.Trim(), StringComparison.OrdinalIgnoreCase)))) &&
                ValidOutput(false) && ValidOutput(true) && (Models(false).Length > 0 || Models(true).Length > 0) &&
                ValidPassword(imageKey, false) && ValidPassword(videoKey, true) &&
                (BuiltIn() || Url(false) != Url(true) || Typed(false) is null || Typed(true) is null || Typed(false) == Typed(true));

            void Refresh()
            {
                if (loading || active.IsCancellationRequested) return;
                try
                {
                    bool valid = Valid();
                    bool ready = valid && AiMediaOutputKinds.All(v => Models(v).Length == 0 || Credential(v) is not null);
                    bool plainHttp = AiMediaOutputKinds.Any(v => Models(v).Length != 0 &&
                        Url(v) is { } endpoint && AiMediaProviders.NoKey(endpoint));
                    status.Text = GenerationText(!valid ? "ProfilesInvalid" : ready ? "ProfileKeysReady" : "NoKey") +
                        (plainHttp ? "\n" + GenerationText("PlainHttpWarning") : "");
                    test.IsEnabled = !testing && ready;
                    removeKey.IsEnabled = !testing && windows && AiMediaOutputKinds.Any(v =>
                        Target(v) is { } target && FalCredential.Read(target) is not null);
                    dialog.IsPrimaryButtonEnabled = !testing && valid;
                    dialog.SecondaryButtonText = BuiltIn() ? "" : GenerationText("DeleteProvider");
                    dialog.IsSecondaryButtonEnabled = !testing;
                    imageKey.IsEnabled = !testing && windows && (BuiltIn() || Target(false) is not null);
                    videoKey.IsEnabled = !testing && windows && !BuiltIn() && Target(true) is not null;
                }
                catch (Win32Exception)
                {
                    status.Text = GenerationText("CredentialUnavailable");
                    test.IsEnabled = removeKey.IsEnabled = dialog.IsPrimaryButtonEnabled = false;
                }
            }
            void LoadProvider()
            {
                loading = true;
                var profile = Selected();
                name.Text = ProfileName(profile);
                name.IsEnabled = windows && !BuiltIn();
                type.Items.Clear();
                if (BuiltIn()) type.Items.Add(GenerationText("FalType"));
                else
                {
                    type.Items.Add(GenerationText("CompatibleType"));
                    type.Items.Add(GenerationText("GeminiType"));
                }
                type.SelectedIndex = profile.Type == AiMediaProviders.Gemini ? 1 : 0;
                type.IsEnabled = windows && !BuiltIn();
                imageUrl.IsEnabled = videoUrl.IsEnabled = windows && !BuiltIn();
                imageUrl.Text = profile.ImageUrl ?? "";
                videoUrl.Text = profile.VideoUrl ?? "";
                images.Text = profile.ImageModels ?? "";
                videos.Text = profile.VideoModels ?? "";
                imageKey.Header = GenerationText(BuiltIn() ? "ApiKey" : "ImageKey");
                videoKey.Visibility = BuiltIn() ? Visibility.Collapsed : Visibility.Visible;
                imageUrl.Visibility = videoUrl.Visibility = BuiltIn() ? Visibility.Collapsed : Visibility.Visible;
                imageKey.Password = videoKey.Password = testResult.Text = "";
                loading = false;
                Refresh();
            }
            void Changed()
            {
                if (loading || testing || active.IsCancellationRequested) return;
                if (!BuiltIn())
                {
                    if (Url(false) is { } imageEndpoint && AiMediaProviders.NoKey(imageEndpoint) && imageKey.Password.Length != 0)
                        imageKey.Password = "";
                    if (Url(true) is { } videoEndpoint && AiMediaProviders.NoKey(videoEndpoint) && videoKey.Password.Length != 0)
                        videoKey.Password = "";
                }
                testResult.Text = "";
                Refresh();
            }
            async Task TestAsync()
            {
                if (testing || active.IsCancellationRequested || !test.IsEnabled) return;
                testing = true;
                form.IsHitTestVisible = false;
                var editors = new Control[] { provider, add, name, type, imageUrl, videoUrl, images, videos };
                foreach (var field in editors) field.IsEnabled = false;
                testResult.Text = GenerationText("TestingProvider");
                try
                {
                    Refresh();
                    var results = new List<string>();
                    foreach (bool video in AiMediaOutputKinds)
                    {
                        var models = Models(video);
                        if (models.Length == 0) continue;
                        Uri? url = Url(video);
                        string result = await AiMediaProviders.ProbeAsync(TypeId(), url, Credential(video)!, models,
                            AiMediaProviders.ClientFor(url), active.Token);
                        if (active.IsCancellationRequested) return;
                        results.Add(GenerationText(video ? "Video" : "Image") + ": " + GenerationText(result));
                    }
                    testResult.Text = string.Join("\n", results);
                }
                catch (Win32Exception)
                {
                    if (!active.IsCancellationRequested) testResult.Text = GenerationText("CredentialUnavailable");
                }
                finally
                {
                    if (!active.IsCancellationRequested)
                    {
                        testing = false;
                        form.IsHitTestVisible = true;
                        provider.IsEnabled = images.IsEnabled = videos.IsEnabled = true;
                        add.IsEnabled = windows;
                        name.IsEnabled = type.IsEnabled = imageUrl.IsEnabled = videoUrl.IsEnabled = windows && !BuiltIn();
                        Refresh();
                    }
                }
            }
            provider.SelectionChanged += (_, _) => provider.DispatcherQueue.RunAfterEvent(() =>
            {
                if (!loading && !active.IsCancellationRequested) LoadProvider();
            });
            type.SelectionChanged += (_, _) => type.DispatcherQueue.RunAfterEvent(Changed);
            add.Click += (_, _) => add.DispatcherQueue.RunAfterEvent(() =>
            {
                if (active.IsCancellationRequested || testing) return;
                var draft = new AiMediaProviderProfile(Guid.NewGuid().ToString("N"), GenerationText("NewProvider"),
                    AiMediaProviders.Custom, null, null, null, null);
                profiles.Add(draft);
                provider.Items.Add(ProfileName(draft));
                provider.SelectedIndex = profiles.Count - 1;
            });
            foreach (var field in new[] { name, imageUrl, videoUrl, images, videos })
                field.TextChanged += (_, _) => field.DispatcherQueue.RunAfterEvent(Changed);
            imageKey.PasswordChanged += (_, _) => imageKey.DispatcherQueue.RunAfterEvent(Changed);
            videoKey.PasswordChanged += (_, _) => videoKey.DispatcherQueue.RunAfterEvent(Changed);
            test.Click += (_, _) => test.DispatcherQueue.RunAfterEvent(() => UiTask.Run(TestAsync()));
            removeKey.Click += (_, _) => removeKey.DispatcherQueue.RunAfterEvent(() =>
            {
                if (active.IsCancellationRequested || testing) return;
                try
                {
                    foreach (var key in new[] { Target(false), Target(true) }.OfType<string>().Distinct(StringComparer.Ordinal))
                        FalCredential.Remove(key);
                    imageKey.Password = videoKey.Password = "";
                    Changed();
                }
                catch (Win32Exception) { status.Text = GenerationText("CredentialUnavailable"); }
            });
            LoadProvider();
            try
            {
                ContentDialogResult? result = await DialogGate.ShowAsync(dialog);
                if (result == ContentDialogResult.Primary && Valid())
                {
                    AppSettings current = services.Settings.Current;
                    var profile = Selected();
                    foreach (bool video in AiMediaOutputKinds)
                        if (Typed(video) is { } key && Target(video) is { } target) FalCredential.Save(key, target);
                    var imageList = string.Join(", ", Models(false));
                    var videoList = string.Join(", ", Models(true));
                    if (BuiltIn())
                    {
                        current.AiMediaFalImageModels = imageList;
                        current.AiMediaFalVideoModels = videoList;
                    }
                    else
                    {
                        current.AiMediaProfiles = [.. current.MediaProfiles.Where(p => p.Id != profile.Id),
                            new(profile.Id, name.Text.Trim(), TypeId(), Url(false)?.AbsoluteUri, Url(true)?.AbsoluteUri, imageList, videoList)];
                    }
                    current.AiMediaPreferredProvider = profile.Id;
                    services.Settings.Save();
                    session.Notify(NotificationSeverity.Success, title, GenerationText("ProviderSaved"));
                }
                else if (result == ContentDialogResult.Secondary && !BuiltIn())
                {
                    var profile = Selected();
                    active.Cancel();
                    var confirm = new ContentDialog
                    {
                        XamlRoot = root, Title = GenerationText("DeleteProvider"),
                        Content = ProfileName(profile),
                        PrimaryButtonText = GenerationText("DeleteProvider"), CloseButtonText = GenerationText("Close"),
                        DefaultButton = ContentDialogButton.Close,
                    };
                    if (await DialogGate.ShowAsync(confirm) == ContentDialogResult.Primary)
                    {
                        foreach (var endpoint in new[] { profile.ImageUrl, profile.VideoUrl }.Distinct(StringComparer.Ordinal))
                            if (AiMediaProviders.Endpoint(endpoint, profile.Type) is { } url && !AiMediaProviders.NoKey(url))
                                FalCredential.Remove(AiMediaProviders.ProfileTarget(profile.Id, url));
                        settings.AiMediaProfiles = settings.MediaProfiles.Where(p => p.Id != profile.Id).ToArray();
                        if (settings.AiMediaPreferredProvider == profile.Id) settings.AiMediaPreferredProvider = AiMediaProviders.Fal;
                        services.Settings.Save();
                    }
                }
            }
            finally
            {
                active.Cancel();
                imageKey.Password = videoKey.Password = "";
            }
        }
        catch (Win32Exception)
        {
            session.Notify(NotificationSeverity.Error, title, GenerationText("CredentialUnavailable"));
        }
    }
}
