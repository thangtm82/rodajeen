using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rodaje.App.Services;
using Rodaje.App.Services.Crashes;
using Rodaje.App.Services.LongActions;
using Rodaje.App.Services.Media;
using Rodaje.App.Shell;
using Rodaje.Core.Model;

namespace Rodaje.App.Views.Library;

internal sealed partial class LibraryView
{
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

            string? apiKey = Environment.GetEnvironmentVariable("FAL_KEY")?.Trim();
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                session.Notify(NotificationSeverity.Informational, title, GenerationText("MissingKey"));
                return;
            }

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
            kind.SelectionChanged += (_, _) => ShowModel();
            var dialog = new ContentDialog
            {
                XamlRoot = root,
                Title = title,
                PrimaryButtonText = GenerationText("Start"),
                CloseButtonText = GenerationText("Close"),
                IsPrimaryButtonEnabled = false,
                Content = new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        new TextBlock { Text = GenerationText("Explanation"), TextWrapping = TextWrapping.Wrap },
                        kind, model, aspect, prompt,
                    },
                },
            };
            prompt.TextChanged += (_, _) => dialog.IsPrimaryButtonEnabled = !string.IsNullOrWhiteSpace(prompt.Text);
            if (await DialogGate.ShowAsync(dialog) != ContentDialogResult.Primary || aspect.SelectedIndex < 0 ||
                !ReferenceEquals(session.Project, project))
            {
                return;
            }

            using (LongActionScope? scope = services.LongActions.TryBegin(
                "media.generate-ai", title, GenerationText("Working"), canCancel: true))
            {
                if (scope is null)
                {
                    return;
                }

                string staging = Directory.CreateTempSubdirectory("rodaje-ai-").FullName;
                bool retain = false;
                try
                {
                    string path = await FalMediaGenerator.GenerateAsync(apiKey, prompt.Text.Trim(), kind.SelectedIndex == 1,
                        aspectRatios[aspect.SelectedIndex], staging, scope.Token);
                    scope.Token.ThrowIfCancellationRequested();
                    if (ReferenceEquals(session.Project, project))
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
        catch (MediaProviderException ex)
        {
            session.Notify(NotificationSeverity.Error, GenerationText("Failed"), GenerationText(ex.Key));
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or FormatException)
        {
            session.Notify(NotificationSeverity.Error, GenerationText("Failed"), GenerationText("CheckSetup"));
        }
        finally
        {
            _generatingMedia = false;
            GenerateMediaButton.IsEnabled = true;
        }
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
