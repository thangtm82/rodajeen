using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rodaje.Analysis.Video;
using Rodaje.App.Services;
using Rodaje.App.Localization;
using Rodaje.App.Services.LongActions;
using Rodaje.App.Shell;
using Rodaje.Core.Model;

namespace Rodaje.App.Views.Analysis;

/// <summary>
/// «Estabilizar»: analiza el movimiento de cada clip elegido (o lo toma de la caché), muestra cuánto temblor queda y cuánto
/// se acerca la imagen con cada ajuste (las cifras, del primero) y, al aceptar, pone el efecto en todos en un paso del historial.
/// </summary>
internal static class StabilizeDialog
{
    public static async Task ShowAsync(EditorServices services, LongActionScope? scope = null)
    {
        EditorSession session = services.Session;
        UiText locale = UiText.Current;
        var text = new StabilizeText(locale);
        string title = text.Get("Title");
        (IReadOnlyList<Clip> clips, IReadOnlyList<string> locked) = QuickTools.VideoTargets(session.Project, session.Sequence, session.SelectedClipIds, vision: false, visionText: locale);
        if (clips.Count == 0 || services.Shell.XamlRoot is not { } root)
        {
            session.Notify(NotificationSeverity.Informational, title, locked is [var why, ..] ? why : locale.Get("Analysis.Quick.ChooseVideo"));
            return;
        }

        Clip clip = clips[0];
        var skipped = new List<string>(locked);
        EffectInstance? existing = clip.Effects.Find(e => e.Type == BuiltInEffects.Stabilize);
        double intensityValue = existing?.Parameters.GetValueOrDefault(BuiltInEffects.StabilizeParameters.Intensity)?.Value ?? 0.5;
        bool cropValue = existing?.Options.GetValueOrDefault(BuiltInEffects.StabilizeOptions.Crop) != "off";

        var panel = new StackPanel { Spacing = 2, Width = AnalysisUi.PreviewWidth };
        var status = new TextBlock { Text = text.Get("Analyzing"), TextWrapping = TextWrapping.Wrap };
        var progress = new ProgressBar { Maximum = 1, Width = AnalysisUi.PreviewWidth };
        panel.Children.Add(status);
        panel.Children.Add(progress);

        StabilizationStore store = StabilizationStore.Default;
        var analyses = new List<(string ClipId, string Key, MotionTrack Track)>();
        Slider? intensity = null;
        CheckBox? crop = null;
        void Refresh()
        {
            if (analyses.Count == 0 || intensity is null || crop is null)
            {
                return;
            }

            status.Text = text.Preview(analyses, intensity.Value, crop.IsChecked == true);
        }

        intensity = AnalysisUi.Slider(panel, text.Get("Intensity"), 0, 1, intensityValue, 0.05, text.Intensity, Refresh);
        crop = new CheckBox { Content = text.Get("AutoCrop"), IsChecked = cropValue };
        crop.Checked += (_, _) => Refresh();
        crop.Unchecked += (_, _) => Refresh();
        panel.Children.Add(crop);

        ContentDialog dialog = AnalysisUi.Dialog(root, title, text.Get("Apply"), panel, AnalysisApplyPhase.NeedsAnalysis, text.Get("Cancel"));
        using var cancel = new CancellationTokenSource();
        Task work = Analyze();
        dialog.PrimaryButtonClick += (_, args) => Rodaje.App.Services.Crashes.UiTask.Run(WaitForAnalysis(args));
        async Task WaitForAnalysis(ContentDialogButtonClickEventArgs args)
        {
            // Apagado mientras se espera: un segundo clic no cuenta. Analyze lo vuelve a encender si terminó bien.
            ContentDialogButtonClickDeferral deferral = args.GetDeferral();
            dialog.IsPrimaryButtonEnabled = false;
            try { await work; args.Cancel = analyses.Count == 0; }
            finally { deferral.Complete(); }
        }
        ContentDialogResult? answer = await DialogGate.ShowAsync(dialog);
        await cancel.CancelAsync();
        try
        {
            await work;
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (answer != ContentDialogResult.Primary)
        {
            return;
        }

        var (step, count) = VideoAnalysisEdits.StabilizeBatch(session.Sequence, analyses, intensity.Value, crop.IsChecked == true);
        if (step is not null && session.Execute(step) && clips.Count + locked.Count > 1)
        {
            session.Notify(NotificationSeverity.Success, title, text.Summary(count, skipped),
                new NotificationAction(text.Get("Undo"), () => session.Undo()));
        }

        async Task Analyze()
        {
            string? failure = null;
            for (int i = 0; i < clips.Count; i++)
            {
                int index = i;
                string message = text.Progress(i, clips.Count);
                status.Text = message;
                try
                {
                    (string key, MotionTrack track) = await ClipVideoSource.AnalyzeMotionAsync(session, clips[i], store,
                        new Progress<double>(p => scope?.Report(progress.Value = (index + p) / clips.Count, message)), cancel.Token, text);
                    analyses.Add((clips[i].Id, key, track));
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Un clip que no se puede analizar no detiene a los demás: se cuenta al final.
                    failure ??= ex.Message;
                    skipped.Add(ex.Message);
                }
            }

            progress.Visibility = Visibility.Collapsed;
            if (analyses.Count == 0)
            {
                status.Text = text.Format("Failed", failure ?? "");
                return;
            }

            scope?.Report(1, text.Get("Ready"));
            Refresh();
            dialog.IsPrimaryButtonEnabled = true;
        }
    }
}
