using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;
using Rodaje.Analysis;
using Rodaje.Analysis.Ducking;
using Rodaje.App.Services;
using Rodaje.App.Services.LongActions;
using Rodaje.App.Localization;
using Rodaje.App.Services.Modules;
using Rodaje.App.Shell;
using Rodaje.App.Theme;
using Rodaje.Core.Commands;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;

namespace Rodaje.App.Views.Analysis;

/// <summary>
/// «Bajar música bajo la voz» (ducking): el clip seleccionado es la música; se busca la voz en otra pista (sus clips que se cruzan con la
/// música) y la música baja con keyframes de volumen antes de cada frase. Un paso del historial.
/// </summary>
internal static class DuckingDialog
{
    /// <summary>El detector; cuando exista el módulo VAD se elige aquí sin tocar el resto.</summary>
    internal static IVoiceActivityDetector Detector { get; set; } = new EnergyVoiceDetector();

    public static async Task ShowAsync(EditorServices services, LongActionScope? scope = null)
    {
        UiText locale = UiText.Current;
        var text = new AudioAnalysisText(locale);
        string title = QuickTools.AnalysisLabel(locale, AnalysisCommands.Ducking);
        EditorSession session = services.Session;
        if (ClipAudioSource.SelectedAudioClip(session) is not { } music || services.Shell.XamlRoot is not { } root)
        {
            session.Notify(NotificationSeverity.Informational, title, locale.Get("Analysis.Quick.ChooseMusic"));
            return;
        }

        Track musicTrack = session.Sequence.FindClip(music.Id)!.Value.Track;
        List<Track> voiceTracks = [.. session.Sequence.AllTracks.Where(t => t != musicTrack && VoiceClips(session, t, music).Count > 0)];
        if (voiceTracks.Count == 0)
        {
            session.Notify(NotificationSeverity.Informational, title, locale.Get("Analysis.Quick.NeedsOverlappingVoice"));
            return;
        }

        var panel = new StackPanel { Spacing = 2, Width = AnalysisUi.PreviewWidth };
        var trackBox = new ComboBox { ItemsSource = voiceTracks.Select(t => text.VoiceTrack(t.Name)).ToList(), SelectedIndex = 0, Width = AnalysisUi.PreviewWidth };
        var status = new TextBlock { Text = text.Get("Ducking.Working"), TextWrapping = TextWrapping.Wrap };
        var progress = new ProgressBar { Maximum = 1, Width = AnalysisUi.PreviewWidth };
        Canvas preview = AnalysisUi.Preview();
        AutomationProperties.SetName(trackBox, text.Get("Ducking.VoiceTrack"));
        panel.Children.Add(trackBox);
        panel.Children.Add(new TextBlock { Text = text.Get("Ducking.AdditiveHelp"), TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(status);
        panel.Children.Add(progress);
        panel.Children.Add(preview);

        var options = new DuckingOptions();
        List<TimeRange> voice = [];
        List<GainPoint> plan = [];
        string method = Detector.Name;
        bool ready = false;
        Slider? reduction = null, anticipation = null, release = null;
        double origin = music.Start.ToSeconds();
        double length = music.Duration.ToSeconds();
        void Refresh()
        {
            if (!ready || reduction is null || anticipation is null || release is null)
            {
                return;
            }

            options = options with { ReductionDb = reduction.Value, Anticipation = anticipation.Value, Release = release.Value };
            plan = DuckingPlanner.Plan(voice, options);
            IEnumerable<TimeRange> ducked = plan.Chunk(4).Where(c => c.Length == 4).Select(c => new TimeRange(c[0].Time - origin, c[3].Time - origin));
            AnalysisUi.DrawRanges(preview, length, ducked, ThemeResources.Color("VoiceMarkColor"));
            status.Text = text.DuckingResult(voice.Count, options.ReductionDb, method);
        }

        reduction = AnalysisUi.Slider(panel, text.Get("Ducking.Reduction"), -30, -3, options.ReductionDb, 1, AnalysisUi.Db, Refresh);
        anticipation = AnalysisUi.Slider(panel, text.Get("Ducking.Anticipation"), DuckingOptions.MinimumAnticipation, 0.5, options.Anticipation, 0.01, AnalysisUi.Ms, Refresh);
        release = AnalysisUi.Slider(panel, text.Get("Ducking.Release"), 0.1, 2, options.Release, 0.05, text.Seconds, Refresh);

        ContentDialog dialog = AnalysisUi.Dialog(root, title, text.Get("Apply"), panel, closeText: text.Get("Cancel"));
        CancellationTokenSource cancel = new();
        Task analysis = Analyze(voiceTracks[0], cancel.Token);
        trackBox.SelectionChanged += (_, _) =>
        {
            cancel.Cancel();
            cancel.Dispose();
            cancel = new CancellationTokenSource();
            ready = false;
            dialog.IsPrimaryButtonEnabled = false;
            analysis = Analyze(voiceTracks[Math.Max(0, trackBox.SelectedIndex)], cancel.Token);
        };

        ContentDialogResult? answer = await DialogGate.ShowAsync(dialog);
        await cancel.CancelAsync();
        try
        {
            await services.LongActions.ShowCancellingAsync(title, analysis, scope);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        finally
        {
            cancel.Dispose();
        }

        if (answer != ContentDialogResult.Primary || plan.Count == 0 || session.Sequence.FindClip(music.Id) is null)
        {
            return;
        }

        (Time, double)[] envelope = [.. plan.Select(p => (Time.FromSeconds(Math.Max(0, p.Time)), p.OffsetDb))];
        session.Execute(Edits.Duck(session.SequenceId, [music.Id], envelope));

        async Task Analyze(Track track, CancellationToken token)
        {
            try
            {
                progress.Visibility = Visibility.Visible;
                status.Text = text.Get("Ducking.Working");
                List<Clip> clips = VoiceClips(session, track, music);
                var found = new List<TimeRange>();
                for (int i = 0; i < clips.Count; i++)
                {
                    Clip clip = clips[i];
                    IVoiceActivityDetector detector = Detector;
                    IVoiceActivitySession detection = detector.Begin(ClipAudioSource.SampleRate, ClipAudioSource.Channels);
                    int index = i;
                    await ClipAudioSource.AnalyzeAsync(session, clip, detection, new Progress<double>(p => scope?.Report(progress.Value = (index + p) / clips.Count, text.Get("Ducking.FindingVoice"))), token);
                    // Con el módulo de IA, aquí puede arrancar (hasta 30 s en frío): la barra se mueve sin porcentaje.
                    progress.IsIndeterminate = true;
                    IReadOnlyList<TimeRange> ranges = await detection.FinishAsync(token);
                    method = detector switch
                    {
                        ModuleVoiceDetector module => module.DisplayMethod(detection, text),
                        EnergyVoiceDetector => text.Get("Silence.VoiceBand"),
                        _ => detection.MethodName,
                    };
                    progress.IsIndeterminate = false;
                    foreach (TimeRange r in ranges)
                    {
                        (Time start, Time end) = ClipAudioMap.ToTimeline(clip, r);
                        found.Add(new(start.ToSeconds(), end.ToSeconds()));
                    }
                }

                token.ThrowIfCancellationRequested();
                voice = TimeRange.Merge(found);
                progress.Visibility = Visibility.Collapsed;
                scope?.Report(1, text.Get("Ready"));
                ready = true;
                Refresh();
                dialog.IsPrimaryButtonEnabled = plan.Count > 0;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                status.Text = text.AudioReadError(ex.Message);
                progress.Visibility = Visibility.Collapsed;
            }
        }
    }

    /// <summary>Clips con sonido de la pista que se cruzan con la música.</summary>
    private static List<Clip> VoiceClips(EditorSession session, Track track, Clip music) =>
        [.. track.Clips.Where(c => c.Id != music.Id && c.Start < music.End && c.End > music.Start && ClipAudioSource.HasAudio(session, c))];
}
