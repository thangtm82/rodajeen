using System.Net.Http;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Crashes;
using Rodaje.App.Services.Inspector;
using Rodaje.Core.Model;

namespace Rodaje.App.Shell;

internal sealed partial class TitleBar
{
    private void OnAiEditorClick(object sender, RoutedEventArgs args) => UiTask.Run(ShowAiEditorAsync());

    private static Clip? AiTarget(EditorSession session)
    {
        if (session.IsPlaying || session.IsSourceActive)
        {
            return null;
        }

        Clip? target = null;
        foreach (string id in session.SelectedClipIds)
        {
            if (session.Sequence.FindClip(id) is { } item && item.Track.Kind == TrackKind.Video)
            {
                if (target != null || item.Track.Locked || session.EditPosition < item.Clip.Start
                    || session.EditPosition >= item.Clip.End
                    || ClipPropertyEditor.FindEffect(item.Clip, BuiltInEffects.Transform) is { Enabled: false })
                {
                    return null;
                }

                target = item.Clip;
            }
        }

        return target;
    }

    private async Task ShowAiEditorAsync()
    {
        if (_services is not { } services || DialogGate.IsOpen || XamlRoot is not { } root)
        {
            return;
        }

        var session = services.Session;
        bool es = UiText.Current.Language == "es";
        var dialog = new ContentDialog { XamlRoot = root, Title = UiText.Current.Get("AiEditor.Title"), CloseButtonText = es ? "Cerrar" : "Close" };
        if (AiTarget(session) is not { } clip)
        {
            dialog.Content = es
                ? "Pausa la línea de tiempo y coloca el cursor sobre un único clip de video seleccionado, desbloqueado y con transformación activa."
                : "Pause the timeline and place the playhead over one selected, unlocked video clip with transforms enabled.";
            await DialogGate.ShowAsync(dialog);
            return;
        }

        var sequence = session.Sequence;
        var position = session.EditPosition;
        var prompt = new TextBox
        {
            Header = es ? "Instrucciones de edición de video" : "Video editing instructions",
            PlaceholderText = es ? "Escala al 125 %, gira 15 grados y aumenta la exposición 0,5 EV" : "Set scale to 125%, rotate 15 degrees and increase exposure by 0.5 EV",
            AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MaxLength = 1000, Height = 100,
        };
        var generate = new Button { Content = es ? "Proponer cambios" : "Generate edits", IsEnabled = false };
        var preview = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var panel = new StackPanel { Spacing = 12 };
        panel.Children.Add(new TextBlock
        {
            Text = es ? "Solo se envía el texto a Ollama local (qwen2.5:3b). Puedes ajustar transformación, color, viñeta y desenfoque."
                      : "Only the prompt goes to local Ollama (qwen2.5:3b). You can adjust transform, color, vignette and blur.",
            TextWrapping = TextWrapping.Wrap,
        });
        panel.Children.Add(prompt);
        panel.Children.Add(generate);
        panel.Children.Add(preview);
        dialog.Content = panel;
        dialog.PrimaryButtonText = es ? "Aplicar" : "Apply";
        dialog.IsPrimaryButtonEnabled = false;
        using var cancel = new CancellationTokenSource();
        AiEditor.Plan? plan = null;
        prompt.TextChanged += (_, _) =>
        {
            plan = null;
            preview.Text = string.Empty;
            dialog.IsPrimaryButtonEnabled = false;
            generate.IsEnabled = !string.IsNullOrWhiteSpace(prompt.Text);
        };
        generate.Click += (_, _) => UiTask.Run(GenerateAsync());

        async Task GenerateAsync()
        {
            plan = null;
            dialog.IsPrimaryButtonEnabled = generate.IsEnabled = prompt.IsEnabled = false;
            preview.Text = es ? "Generando…" : "Generating…";
            try
            {
                var proposal = await AiEditor.GenerateAsync(prompt.Text, cancel.Token);
                if (!cancel.IsCancellationRequested)
                {
                    plan = proposal;
                    preview.Text = proposal.Describe(es);
                    dialog.IsPrimaryButtonEnabled = true;
                }
            }
            catch (Exception ex) when (ex is JsonException or HttpRequestException or OperationCanceledException)
            {
                if (!cancel.IsCancellationRequested)
                {
                    preview.Text = ex is JsonException
                        ? (es ? "Propuesta no válida. Indica valores absolutos." : "Invalid proposal. Specify absolute values.")
                        : (es ? "Comprueba Ollama y ejecuta ollama pull qwen2.5:3b." : "Check Ollama and run ollama pull qwen2.5:3b.");
                }
            }
            finally
            {
                if (!cancel.IsCancellationRequested)
                {
                    prompt.IsEnabled = generate.IsEnabled = true;
                }
            }
        }

        var result = await DialogGate.ShowAsync(dialog);
        cancel.Cancel();
        if (result == ContentDialogResult.Primary && plan != null &&
            (session.Sequence != sequence || session.EditPosition != position || AiTarget(session) != clip
             || !session.Execute(plan.Command(sequence.Id, clip.Id, position))))
        {
            await DialogGate.ShowAsync(new ContentDialog
            {
                XamlRoot = root, Title = UiText.Current.Get("AiEditor.Title"), CloseButtonText = es ? "Cerrar" : "Close",
                Content = es ? "No se aplicaron cambios. Comprueba la selección." : "No edits applied. Check the selection.",
            });
        }
    }
}
