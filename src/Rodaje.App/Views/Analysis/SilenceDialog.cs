using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rodaje.Analysis;
using Rodaje.Analysis.Ducking;
using Rodaje.Analysis.Silence;
using Rodaje.App.Services;
using Rodaje.App.Services.LongActions;
using Rodaje.App.Services.Modules;
using Rodaje.App.Localization;
using Rodaje.App.Shell;
using Rodaje.App.Theme;
using Rodaje.Core.Commands;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;

namespace Rodaje.App.Views.Analysis;

/// <summary>
/// «Quitar silencios»: analiza el audio del clip, muestra en rojo lo que se corta y, al aceptar, lo quita en un paso del
/// historial con el ripple de la sesión. Mover los ajustes vuelve a detectar al instante (la envolvente queda en memoria).
/// </summary>
internal static class SilenceDialog
{
    internal static IVoiceActivityDetector Detector { get; set; } = new EnergyVoiceDetector();

    public static async Task ShowAsync(EditorServices services, LongActionScope? scope = null)
    {
        UiText locale = UiText.Current;
        var text = new AudioAnalysisText(locale);
        string title = QuickTools.AnalysisLabel(locale, "analysis.silences");
        EditorSession session = services.Session;
        if (ClipAudioSource.SelectedAudioClip(session) is not { } clip || services.Shell.XamlRoot is not { } root)
        {
            session.Notify(NotificationSeverity.Informational, title, locale.Get("Analysis.Quick.ChooseAudio"));
            return;
        }

        var panel = new StackPanel { Spacing = 2, Width = AnalysisUi.PreviewWidth };
        var status = new TextBlock { Text = text.Get("Working"), TextWrapping = TextWrapping.Wrap };
        var progress = new ProgressBar { Maximum = 1, Width = AnalysisUi.PreviewWidth };
        Canvas preview = AnalysisUi.Preview();
        panel.Children.Add(status);
        panel.Children.Add(progress);
        panel.Children.Add(preview);

        ModuleVoiceDetector? moduleDetector = Detector as ModuleVoiceDetector;
        bool useVad = moduleDetector?.UsesModuleAt(ClipAudioSource.SampleRate) == true;
        string method = text.Get("Silence.AudioLevel");
        (Time sourceIn, Time sourceOut) = ClipAudioMap.SourceWindow(clip);
        double duration = (sourceOut - sourceIn).ToSeconds();
        var envelope = new LevelEnvelope(ClipAudioSource.SampleRate, ClipAudioSource.Channels);
        IReadOnlyList<TimeRange>? voice = null;
        SilenceAnalysis? result = null;
        bool ready = false;
        var options = new SilenceOptions();
        Slider? threshold = null, minimum = null, margin = null;
        ContentDialog dialog = AnalysisUi.Dialog(root, title, text.Get("Silence.Remove"), panel, closeText: text.Get("Cancel"));
        void Refresh()
        {
            if (!ready || (!useVad && threshold is null) || minimum is null || margin is null)
            {
                return;
            }

            options = options with
            {
                ThresholdDb = threshold?.Value ?? options.ThresholdDb,
                MinimumSilence = minimum.Value,
                PaddingBefore = margin.Value,
                PaddingAfter = margin.Value,
            };
            result = voice is null
                ? SilenceDetector.Detect(envelope, options)
                : SilenceDetector.DetectFromVoice(voice, duration, options);
            AnalysisUi.DrawRanges(preview, result.Duration, result.Cuts, ThemeResources.Color("CutMarkColor"));
            status.Text = text.SilenceResult(result, method);
            dialog.IsPrimaryButtonEnabled = result.Cuts.Count > 0;
        }

        if (!useVad)
        {
            threshold = AnalysisUi.Slider(panel, text.Get("Silence.Threshold"), -60, -10, options.ThresholdDb, 1, AnalysisUi.Db, Refresh);
        }
        minimum = AnalysisUi.Slider(panel, text.Get("Silence.Minimum"), 0.1, 3, options.MinimumSilence, 0.05, text.Seconds, Refresh);
        margin = AnalysisUi.Slider(panel, text.Get("Silence.Padding"), 0, 0.5, options.PaddingBefore, 0.01, AnalysisUi.Ms, Refresh);
        var ripple = new CheckBox { Content = text.Get("Silence.Ripple"), IsChecked = true };
        panel.Children.Add(ripple);

        using var cancel = new CancellationTokenSource();
        Task analysis = Analyze();
        ContentDialogResult? answer = await DialogGate.ShowAsync(dialog);
        await cancel.CancelAsync();
        try
        {
            await analysis;
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (answer != ContentDialogResult.Primary || result is null || result.Cuts.Count == 0 || session.Sequence.FindClip(clip.Id) is null)
        {
            return;
        }

        List<(Time Start, Time End)> spans = ClipAudioMap.ToTimeline(clip, result.Cuts);
        session.Execute(Edits.RemoveSilences(session.SequenceId, clip.Id, spans, ripple.IsChecked == true, session.Timeline.RippleScope));

        async Task Analyze()
        {
            try
            {
                if (useVad && moduleDetector is not null)
                {
                    IVoiceActivitySession detection = moduleDetector.Begin(ClipAudioSource.SampleRate, ClipAudioSource.Channels);
                    await ClipAudioSource.AnalyzeAsync(session, clip, detection, new Progress<double>(p => scope?.Report(progress.Value = p, text.Get("Working"))), cancel.Token);
                    voice = await detection.FinishAsync(cancel.Token);
                    method = moduleDetector.DisplayMethod(detection, text);
                }
                else
                {
                    await ClipAudioSource.AnalyzeAsync(session, clip, envelope, new Progress<double>(p => scope?.Report(progress.Value = p, text.Get("Working"))), cancel.Token);
                }
                progress.Visibility = Visibility.Collapsed;
                scope?.Report(1, text.Get("Ready"));
                ready = true;
                Refresh();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                status.Text = text.AudioReadError(ex.Message);
                progress.Visibility = Visibility.Collapsed;
            }
        }
    }
}
