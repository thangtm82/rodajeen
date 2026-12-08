using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rodaje.App.Services;
using Rodaje.App.Services.Crashes;
using Rodaje.App.Services.Modules;
using Rodaje.App.Services.Shortcuts;
using Rodaje.App.Shell;
using Rodaje.App.Views.Inspector;
using Rodaje.Core.Model;
using Rodaje.Modules.Protocol;

namespace Rodaje.App.Views.Library;

internal sealed partial class LibraryView
{
    private const string GenerateModule = "modulo-generar-media";
    private const string GenerateImage = "generate-image";
    private const string GenerateVideo = "generate-video";
    private bool _generatingMedia;
    private (string Path, Project Project)? _generatedMedia;

    private string GenerationText(string key) => _text.Get("Library.GenerateMedia." + key);

    private void OnGenerateMediaClick(object sender, RoutedEventArgs e) => UiTask.Run(GenerateMediaAsync());

    private async Task GenerateMediaAsync()
    {
        if (_generatingMedia || DialogGate.IsOpen || _services is not { } services || XamlRoot is not { } root)
        {
            return;
        }

        _generatingMedia = true;
        GenerateMediaButton.IsEnabled = false;
        EditorSession session = services.Session;
        string title = GenerationText("Title");
        try
        {
            if (_generatedMedia is { } pending)
            {
                if (ReferenceEquals(session.Project, pending.Project))
                {
                    await ReviewGeneratedMediaAsync(services, root);
                    return;
                }

                ClearGeneratedMedia();
            }

            if (services.Modules is not { } modules || modules.Find(GenerateModule) is not { } addon ||
                !addon.Offers(GenerateImage) || !addon.Offers(GenerateVideo))
            {
                var missing = new ContentDialog
                {
                    XamlRoot = root,
                    Title = title,
                    Content = new TextBlock { Text = GenerationText("NeedsModule"), TextWrapping = TextWrapping.Wrap },
                    PrimaryButtonText = GenerationText("OpenAddOns"),
                    SecondaryButtonText = GenerationText("Settings"),
                    CloseButtonText = GenerationText("Close"),
                };
                ContentDialogResult? action = await DialogGate.ShowAsync(missing);
                if (action == ContentDialogResult.Primary)
                {
                    services.Shortcuts.Invoke(ActionIds.ShowPlugins);
                }
                else if (action == ContentDialogResult.Secondary)
                {
                    await ShowAiMediaSettingsAsync(session, root);
                }

                return;
            }

            bool supportsSavedKey = Version.TryParse(addon.Version, out Version? version) &&
                version >= new Version(1, 1, 0);
            bool hasSavedKey = Rodaje.AiMedia.FalCredential.Read() is not null;
            bool canGenerate = hasSavedKey ? supportsSavedKey : Rodaje.AiMedia.FalCredential.EnvironmentKey() is not null;
            var setupStatus = new TextBlock
            {
                Text = GenerationText(canGenerate ? "ProviderFal" : hasSavedKey ? "UpdateAddon" : "MissingKey"),
                TextWrapping = TextWrapping.Wrap,
            };

            Project project = session.Project;
            var kind = new ComboBox { Header = GenerationText("Kind"), SelectedIndex = -1 };
            kind.Items.Add(GenerationText("Image"));
            kind.Items.Add(GenerationText("Video"));
            kind.SelectedIndex = 0;
            var prompt = new TextBox
            {
                Header = GenerationText("Prompt"),
                MaxLength = 2500,
                AcceptsReturn = true,
                MinHeight = 85,
                TextWrapping = TextWrapping.Wrap,
            };
            string[] aspectRatios = ["9:16", "16:9", "1:1"];
            var aspect = new ComboBox { Header = GenerationText("AspectRatio") };
            foreach (string ratio in aspectRatios)
            {
                aspect.Items.Add(ratio);
            }

            aspect.SelectedIndex = 0;
            var model = new TextBlock { TextWrapping = TextWrapping.Wrap };
            void ShowModel() => model.Text = GenerationText(kind.SelectedIndex == 1 ? "VideoModel" : "ImageModel");
            ShowModel();
            kind.SelectionChanged += (_, _) => kind.DispatcherQueue.RunAfterEvent(ShowModel);
            var dialog = new ContentDialog
            {
                XamlRoot = root,
                Title = title,
                PrimaryButtonText = GenerationText("Start"),
                SecondaryButtonText = GenerationText("Settings"),
                CloseButtonText = GenerationText("Close"),
                IsPrimaryButtonEnabled = false,
                Content = new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        new TextBlock { Text = GenerationText("Explanation"), TextWrapping = TextWrapping.Wrap },
                        setupStatus, kind, model, aspect, prompt,
                    },
                },
            };
            prompt.TextChanged += (_, _) => dialog.IsPrimaryButtonEnabled = canGenerate && !string.IsNullOrWhiteSpace(prompt.Text);
            ContentDialogResult? choice = await DialogGate.ShowAsync(dialog);
            if (choice == ContentDialogResult.Secondary)
            {
                await ShowAiMediaSettingsAsync(session, root);
                return;
            }

            if (choice != ContentDialogResult.Primary || aspect.SelectedIndex < 0 ||
                !ReferenceEquals(session.Project, project))
            {
                return;
            }

            string staging = Directory.CreateTempSubdirectory("rodaje-ai-").FullName;
            bool retain = false;
            try
            {
                bool video = kind.SelectedIndex == 1;
                var request = new JsonObject
                {
                    ["prompt"] = prompt.Text.Trim(),
                    ["aspectRatio"] = aspectRatios[aspect.SelectedIndex],
                    ["staging"] = staging,
                };
                using JsonDocument parameters = JsonDocument.Parse(request.ToJsonString());
                ModuleResult result = await modules.InvokeAsync(addon.Id, video ? GenerateVideo : GenerateImage,
                    parameters.RootElement, GenerationText("Working"));
                if (!TryReadGeneratedMedia(result.Value, staging, video, out string? path, out string error))
                {
                    session.Notify(NotificationSeverity.Error, GenerationText("Failed"), GenerationText(error));
                    return;
                }

                if (path is not null && ReferenceEquals(session.Project, project))
                {
                    _generatedMedia = (path, project);
                    retain = true;
                }
            }
            finally
            {
                if (!retain)
                {
                    RemoveStaging(staging);
                }
            }

            if (_generatedMedia is not null)
            {
                if (DialogGate.IsOpen)
                {
                    session.Notify(NotificationSeverity.Success, title, GenerationText("Ready"));
                }
                else
                {
                    await ReviewGeneratedMediaAsync(services, root);
                }
            }
        }
        catch (OperationCanceledException)
        {
            session.Notify(NotificationSeverity.Informational, title, GenerationText("Stopped"));
        }
        catch (Exception ex) when (ex is Win32Exception or ModuleException or IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or FormatException)
        {
            session.Notify(NotificationSeverity.Error, GenerationText("Failed"), GenerationText("CheckSetup"));
        }
        finally
        {
            _generatingMedia = false;
            GenerateMediaButton.IsEnabled = true;
        }
    }

    private static bool TryReadGeneratedMedia(JsonElement? value, string staging, bool video,
        out string? path, out string error)
    {
        path = null;
        error = "InvalidResponse";
        if (value is not { ValueKind: JsonValueKind.Object } output)
        {
            return false;
        }

        if (output.TryGetProperty("errorKey", out JsonElement key) && key.ValueKind == JsonValueKind.String)
        {
            error = key.GetString() switch
            {
                "MissingKey" or "InvalidKey" or "CredentialUnavailable" or "InvalidPrompt" or "InvalidAspect" or "InvalidStaging" or
                "ProviderTimeout" or "CheckSetup" or "InvalidResponse" or "RateLimited" or "PaymentRequired" or
                "ProviderFailed" or "InvalidMedia" or "NoImage" or "NoVideo" or "TooLarge" => key.GetString()!,
                _ => "ProviderFailed",
            };
            return false;
        }

        if (!output.TryGetProperty("fileName", out JsonElement name) || name.ValueKind != JsonValueKind.String ||
            name.GetString() is not { Length: > 0 and <= 128 } file ||
            file.IndexOfAny(['/', '\\', ':']) >= 0 ||
            !file.StartsWith("rodaje-ai-", StringComparison.Ordinal) ||
            !string.Equals(Path.GetExtension(file), video ? ".mp4" : ".png", StringComparison.Ordinal))
        {
            return false;
        }

        string candidate = Path.Combine(staging, file);
        if (!File.Exists(candidate) || (File.GetAttributes(candidate) & FileAttributes.ReparsePoint) != 0)
        {
            return false;
        }

        path = candidate;
        return true;
    }

    private async Task ReviewGeneratedMediaAsync(EditorServices services, XamlRoot root)
    {
        if (_generatedMedia is not { } pending)
        {
            return;
        }

        EditorSession session = services.Session;
        var preview = new Button { Content = GenerationText("Preview") };
        preview.Click += (_, _) =>
        {
            try
            {
                using Process? process = Rodaje.App.Shell.SystemAccess.Start(new ProcessStartInfo(pending.Path) { UseShellExecute = true });
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
            {
                session.Notify(NotificationSeverity.Warning, GenerationText("PreviewFailed"), ex.Message);
            }
        };

        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = GenerationText("Review"),
            PrimaryButtonText = GenerationText("Add"),
            CloseButtonText = GenerationText("Discard"),
            Content = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new TextBlock { Text = GenerationText("ReviewDescription"), TextWrapping = TextWrapping.Wrap },
                    preview,
                },
            },
        };
        ContentDialogResult? answer = await DialogGate.ShowAsync(dialog);
        if (answer is null)
        {
            session.Notify(NotificationSeverity.Success, GenerationText("Title"), GenerationText("Ready"));
            return;
        }

        try
        {
            if (answer != ContentDialogResult.Primary || !ReferenceEquals(session.Project, pending.Project))
            {
                return;
            }

            string directory = GeneratedMedia.Ensure(session.FilePath, services.Settings.Current.GeneratedMediaFolder);
            string durable = Path.Combine(directory, Path.GetFileName(pending.Path));
            bool imported = false;
            bool created = false;
            try
            {
                await using (FileStream source = File.OpenRead(pending.Path))
                await using (FileStream destination = new(durable, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                {
                    created = true;
                    await source.CopyToAsync(destination);
                }

                if (ReferenceEquals(session.Project, pending.Project))
                {
                    ImportResult result = await session.ImportMediaAsync([durable]);
                    imported = result.MediaIds.Count > 0;
                }

                if (!imported)
                {
                    session.Notify(NotificationSeverity.Warning, GenerationText("Failed"), GenerationText("NotImported"));
                }
            }
            finally
            {
                if (created && !imported)
                {
                    try { File.Delete(durable); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }
        finally
        {
            ClearGeneratedMedia();
        }
    }

    private void ClearGeneratedMedia()
    {
        if (_generatedMedia is { } staged)
        {
            _generatedMedia = null;
            RemoveStaging(Path.GetDirectoryName(staged.Path)!);
        }
    }

    private static void RemoveStaging(string directory)
    {
        try { Directory.Delete(directory, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
