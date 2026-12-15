using Rodaje.App.Services.Modules;
using Rodaje.App.Services.Shortcuts;
using Rodaje.Modules.Protocol;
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
        if (services.Modules is not { } modules || modules.Find(AiEditor.ModuleId) is not { } addon || !addon.Offers(AiEditor.Function))
        {
            dialog.Content = es ? "Instala el complemento AiEditor desde Complementos." : "Install the AiEditor add-on from Add-ons.";
            dialog.PrimaryButtonText = es ? "Complementos" : "Add-ons";
            dialog.SecondaryButtonText = es ? "Ajustes" : "Settings";
            var action = await DialogGate.ShowAsync(dialog);
            if (action == ContentDialogResult.Primary) services.Shortcuts.Invoke(ActionIds.ShowPlugins);
            else if (action == ContentDialogResult.Secondary) await ShowAiEditorSettingsAsync(root, es);
            return;
        }
        dialog.SecondaryButtonText = es ? "Ajustes" : "Settings";
        if (AiTarget(session) is not { } clip)
        {
            dialog.Content = es
                ? "Pausa la línea de tiempo y coloca el cursor sobre un único clip de video seleccionado, desbloqueado y con transformación activa."
                : "Pause the timeline and place the playhead over one selected, unlocked video clip with transforms enabled.";
            if (await DialogGate.ShowAsync(dialog) == ContentDialogResult.Secondary) await ShowAiEditorSettingsAsync(root, es);
            return;
        }

        string model = services.Settings.Current.AiEditorModel is { } saved && AiEditor.ValidModel(saved) ? saved : AiEditor.DefaultModel;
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
            Text = es ? $"Solo se envía texto a Ollama local ({model})." : $"Only text is sent to local Ollama ({model}).",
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
                var proposal = await AiEditor.GenerateAsync(modules, model, prompt.Text, cancel.Token);
                if (!cancel.IsCancellationRequested)
                {
                    plan = proposal;
                    preview.Text = proposal.Describe(es);
                    dialog.IsPrimaryButtonEnabled = true;
                }
            }
            catch (Exception ex) when (ex is JsonException or ModuleException or OperationCanceledException or IOException)
            {
                if (!cancel.IsCancellationRequested)
                {
                    preview.Text = es ? "Comprueba el complemento, Ollama, el modelo y los valores absolutos." : "Check the add-on, Ollama, model and absolute values.";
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
        if (result == ContentDialogResult.Secondary)
        {
            await ShowAiEditorSettingsAsync(root, es);
            return;
        }
        if (result == ContentDialogResult.Primary && plan != null &&
            (modules.Find(AiEditor.ModuleId) is not { } current || !current.Offers(AiEditor.Function) || session.Sequence != sequence || session.EditPosition != position || AiTarget(session) != clip
             || !session.Execute(plan.Command(sequence.Id, clip.Id, position))))
        {
            await DialogGate.ShowAsync(new ContentDialog
            {
                XamlRoot = root, Title = UiText.Current.Get("AiEditor.Title"), CloseButtonText = es ? "Cerrar" : "Close",
                Content = es ? "No se aplicaron cambios. Comprueba la selección." : "No edits applied. Check the selection.",
            });
        }
    }
    private async Task ShowAiEditorSettingsAsync(XamlRoot root, bool es)
    {
        if (_services is not { } services) return;
        var model = new TextBox { Header = UiText.Current.Get("AiEditor.Settings.Model"), MaxLength = 128,
            Text = services.Settings.Current.AiEditorModel ?? AiEditor.DefaultModel };
        var dialog = new ContentDialog
        {
            XamlRoot = root, Title = es ? "Ajustes de AiEditor" : "AiEditor Settings",
            PrimaryButtonText = es ? "Guardar" : "Save", CloseButtonText = es ? "Cancelar" : "Cancel",
            IsPrimaryButtonEnabled = AiEditor.ValidModel(model.Text.Trim()),
            Content = new StackPanel { Spacing = 8, Children = {
                new TextBlock { Text = UiText.Current.Get("AiEditor.Settings.Endpoint"), TextWrapping = TextWrapping.Wrap }, model } },
        };
        model.TextChanged += (_, _) => dialog.IsPrimaryButtonEnabled = AiEditor.ValidModel(model.Text.Trim());
        if (await DialogGate.ShowAsync(dialog) == ContentDialogResult.Primary && AiEditor.ValidModel(model.Text.Trim()))
        {
            services.Settings.Current.AiEditorModel = model.Text.Trim();
            services.Settings.Save();
        }
    }
}
