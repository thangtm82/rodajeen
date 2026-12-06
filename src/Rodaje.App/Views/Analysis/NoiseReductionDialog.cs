using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Rodaje.App.Services;
using Rodaje.App.Services.LongActions;
using Rodaje.App.Localization;
using Rodaje.App.Services.Modules;
using Rodaje.App.Shell;
using Rodaje.App.Views.Shared;
using Rodaje.Core.Commands;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;
using Rodaje.Modules.Protocol;

namespace Rodaje.App.Views.Analysis;

/// <summary>
/// «Reducir ruido»: limpia la voz de cada clip elegido con modulo-audio-ia (DeepFilterNet3), deja escuchar A/B el original y
/// el limpio (del primero) con la intensidad elegida y, al aplicar, pasa los clips a su audio limpio en un paso del
/// historial. Cancelar o cerrar deja el proyecto como estaba.
/// </summary>
internal static class NoiseReductionDialog
{
    public static async Task ShowAsync(EditorServices services, LongActionScope? scope = null)
    {
        EditorSession session = services.Session;
        UiText locale = UiText.Current;
        var text = new NoiseReductionText(locale);
        string title = QuickTools.AnalysisLabel(locale, AnalysisCommands.ReduceNoise);
        IReadOnlyList<Clip> selected = NoiseReduction.TargetClips(session.Sequence, session.SelectedClipIds, c => ClipAudioSource.HasAudio(session, c));
        if (selected.Count == 0 || services.Shell.XamlRoot is not { } root)
        {
            session.Notify(NotificationSeverity.Informational, title, locale.Get("Analysis.Quick.ChooseNoiseVoice"));
            return;
        }

        if (services.Modules is not { } modules || modules.FindByFunction(NoiseReduction.Function) is not { } module)
        {
            session.Notify(NotificationSeverity.Informational, title, locale.Get("Analysis.Quick.NeedsAudioModule"));
            return;
        }

        var works = new List<(Clip Clip, MediaRef Media, (Time Start, Time End) Window)>();
        var skipped = new List<string>();
        foreach (Clip candidate in selected)
        {
            MediaRef? found = session.Project.FindMedia(candidate.MediaId);
            (Time Start, Time End) span = found is null ? default : NoiseReduction.Window(candidate, found.Duration);
            string? why = session.Sequence.FindClip(candidate.Id) is { Track.Locked: true } locked
                ? locale.Format("Analysis.Quick.TrackLocked", locked.Track.Name)
                : candidate.Speed is { Freeze: true } || found is null ? text.Get("Frozen")
                : span.End - span.Start > NoiseReduction.MaxSpan ? text.Get("TooLong") : null;
            if (why is null)
            {
                works.Add((candidate, found!, span));
            }
            else
            {
                skipped.Add(why);
            }
        }

        if (works.Count == 0)
        {
            session.Notify(NotificationSeverity.Informational, title, skipped[0]);
            return;
        }

        bool several = selected.Count > 1;

        session.Pause();
        var panel = new StackPanel { Spacing = 4, Width = AnalysisUi.PreviewWidth };
        var status = new TextBlock { Text = text.Get("Working"), TextWrapping = TextWrapping.Wrap };
        var progress = new Views.Shared.OperationProgressView { Width = AnalysisUi.PreviewWidth, ShowMessage = false, ShowCancel = false };
        var activity = new ModuleDialogActivity();
        panel.Children.Add(status);
        panel.Children.Add(progress);
        var advice = new Shared.AiAdvicePanel();
        Time totalDuration = works.Aggregate(Time.Zero, (duration, item) => duration + (item.Window.End - item.Window.Start));
        advice.ShowText(text.Estimate(NoiseReduction.Estimate(modules, (Time.Zero, totalDuration))));
        panel.Children.Add(advice.Panel);

        var listen = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Visibility = Visibility.Collapsed };
        var play = new Button { Content = text.Get("Listen") };
        var original = new ToggleButton { Content = text.Get("Original") };
        var cleaned = new ToggleButton { Content = text.Get("Cleaned"), IsChecked = true };
        listen.Children.Add(play);
        listen.Children.Add(original);
        listen.Children.Add(cleaned);
        panel.Children.Add(listen);

        // La escucha A/B se carga después de limpiar; si llega con el diálogo ya cerrado, se suelta al llegar.
        var preview = new DialogOwned<NoisePreview>();
        Slider? intensity = null;
        double reduction = NoiseReduction.MaxReductionDb;
        intensity = AnalysisUi.Slider(panel, text.Get("Intensity"), 6, NoiseReduction.MaxReductionDb, reduction, 1,
            text.Intensity, () =>
            {
                reduction = intensity!.Value;
                preview.Value?.ReductionDb = reduction;
            });
        intensity.IsEnabled = false;
        panel.Children.Add(new TextBlock
        {
            Text = text.Get("IntensityHelp"),
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.7,
        });
        var saveIn = new GeneratedFolderRow(services);
        panel.Children.Add(saveIn.Element);

        void Choose(bool listenOriginal)
        {
            original.IsChecked = listenOriginal;
            cleaned.IsChecked = !listenOriginal;
            preview.Value?.ListenOriginal = listenOriginal;
        }

        original.Click += (_, _) => Choose(true);
        cleaned.Click += (_, _) => Choose(false);
        play.Click += (_, _) =>
        {
            if (preview.Value is not { } listening)
            {
                return;
            }

            if (listening.IsPlaying)
            {
                listening.Stop();
                play.Content = text.Get("Listen");
            }
            else if (listening.Play(out string? problem))
            {
                play.Content = text.Get("Stop");
            }
            else
            {
                status.Text = text.Format("NoOutput", problem ?? string.Empty);
            }
        };

        ContentDialog dialog = AnalysisUi.Dialog(root, title, locale.Get("Analysis.Audio.Apply"), panel, AnalysisApplyPhase.NeedsAnalysis, locale.Get("Analysis.Audio.Cancel"));
        using var cancel = new CancellationTokenSource();
        ModuleJob? job = null;
        int current = 1;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        void ShowActivity()
        {
            string label = works.Count == 1 ? text.Get("WorkingBase") : text.Format("WorkingBatch", current, works.Count);
            ModuleActivityView view = text.Activity(job, cancel.IsCancellationRequested, label);
            progress.Operation = activity.Current(job, cancel.IsCancellationRequested);
            scope?.Report(view.IsIndeterminate ? null : (current - 1 + view.Progress) / works.Count, view.IsIndeterminate ? view.Text : label + "…");
            status.Text = view.Text;
        }

        timer.Tick += (_, _) => ShowActivity();
        ShowActivity();
        timer.Start();

        var results = new List<(Clip Clip, MediaRef Media, CleanAudio Clean)>();
        string? failure = null;
        Task work = CleanAll();
        Task ready = Prepare();
        dialog.PrimaryButtonClick += (_, args) => Rodaje.App.Services.Crashes.UiTask.Run(WaitForReady(args));
        async Task WaitForReady(ContentDialogButtonClickEventArgs args)
        {
            ContentDialogButtonClickDeferral deferral = args.GetDeferral();
            try { await ready; args.Cancel = results.Count == 0; }
            finally { deferral.Complete(); }
        }
        ContentDialogResult? answer = await DialogGate.ShowAsync(dialog);
        timer.Stop();
        preview.Close();
        if (answer != ContentDialogResult.Primary)
        {
            await cancel.CancelAsync();
        }

        try
        {
            await (cancel.IsCancellationRequested ? services.LongActions.ShowCancellingAsync(title, ready, scope) : ready);
        }
        catch (OperationCanceledException)
        {
        }

        if (answer != ContentDialogResult.Primary || results.Count == 0)
        {
            results.ForEach(c => Delete(c.Clean.Path));
            return;
        }

        var commands = new List<ICommand>();
        var files = new List<string>();
        foreach ((Clip clip, MediaRef media, CleanAudio clean) in results)
        {
            scope?.Report(null, text.Get("Saving"));
            string path;
            try
            {
                path = await Task.Run(() => NoiseReduction.Final(clean, reduction));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                skipped.Add(text.Format("SaveFailed", ex.Message));
                Delete(clean.Path);
                continue;
            }

            if (!ReferenceEquals(path, clean.Path))
            {
                Delete(clean.Path);
            }

            try
            {
                path = MoveTo(path, saveIn.Folder);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                session.Notify(NotificationSeverity.Warning, title, text.Format("MoveFailed", Path.GetDirectoryName(path) ?? path));
            }

            if (session.Sequence.FindClip(clip.Id) is null)
            {
                Delete(path);
                continue;
            }

            files.Add(path);
            MediaRef cleanMedia = NoiseReduction.Media(Guid.NewGuid().ToString("N"), clean with { Path = path }, media.Name + " (sin ruido)");
            commands.Add(NoiseReduction.Command(session.SequenceId, clip.Id, cleanMedia, clean.Offset));
        }

        if (NoiseReduction.BatchCommand(commands) is not { } step || !session.Execute(step))
        {
            files.ForEach(Delete);
            if (commands.Count == 0 && skipped.Count > 0)
            {
                session.Notify(NotificationSeverity.Error, title, text.Summary(0, skipped));
            }
        }
        else if (several)
        {
            session.Notify(NotificationSeverity.Success, title, text.Summary(commands.Count, skipped),
                new NotificationAction(locale.Get("Shortcuts.Notice.Undo"), () => session.Undo()));
        }

        async Task CleanAll()
        {
            foreach ((Clip clip, MediaRef media, (Time Start, Time End) window) in works)
            {
                job = null;
                activity.Restart();
                try
                {
                    results.Add((clip, media, await NoiseReduction.RunAsync(modules, module, media.Path, window, saveIn.Folder,
                        text.Format("JobTitle", media.Name), cancel.Token, j => job = j, text.Get("SavingBase"))));
                }
                catch (Exception ex) when (ex is ModuleException or IOException or InvalidOperationException)
                {
                    // Un clip que falla no detiene a los demás: se cuenta al final.
                    string why = ex is ModuleException error ? text.ModuleFailure(module.Name, error) : text.Format("CleanFailed", ex.Message);
                    failure ??= why;
                    skipped.Add(why);
                }

                current = Math.Min(current + 1, works.Count);
            }
        }

        async Task Prepare()
        {
            try
            {
                await work;
                if (results.Count == 0)
                {
                    throw new InvalidOperationException(failure);
                }

                (Clip clip, _, CleanAudio clean) = results[0];
                Time at = session.Sequence.FindClip(clip.Id) is { } found && session.Position >= found.Clip.Start && session.Position < found.Clip.End
                    ? found.Clip.ToSourceTime(session.Position)
                    : clip.SourceIn;
                if (preview.IsClosed)
                {
                    return;
                }

                NoisePreview loaded = await Task.Run(() => NoisePreview.Load(clean, at));
                if (!preview.TrySet(loaded))
                {
                    return;
                }

                loaded.ReductionDb = reduction;
                progress.Visibility = Visibility.Collapsed;
                status.Text = text.Ready(results.Count);
                listen.Visibility = Visibility.Visible;
                intensity.IsEnabled = true;
                dialog.IsPrimaryButtonEnabled = true;
                timer.Stop();
            }
            catch (Exception ex) when (ex is ModuleException or IOException or InvalidOperationException)
            {
                status.Text = results.Count == 0 && failure is not null ? failure : text.Format("CleanFailed", ex.Message);
                progress.Visibility = Visibility.Collapsed;
                dialog.IsPrimaryButtonEnabled = false;
                timer.Stop();
            }
        }
    }

    /// <summary>Si la persona cambió de carpeta mientras se limpiaba, el WAV se pasa a la nueva.</summary>
    private static string MoveTo(string path, string folder)
    {
        if (string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)), Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
        {
            return path;
        }

        string target = Path.Combine(folder, Path.GetFileName(path));
        File.Move(path, target);
        return target;
    }

    private static void Delete(string? path)
    {
        if (path is null)
        {
            return;
        }

        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Queda en la carpeta de medios generados; no estorba.
        }
    }
}
