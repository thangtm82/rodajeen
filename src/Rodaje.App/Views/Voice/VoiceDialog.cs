using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Crashes;
using Rodaje.App.Services.LongActions;
using Rodaje.App.Services.Modules;
using Rodaje.App.Services.Operations;
using Rodaje.App.Services.Voice;
using Rodaje.App.Shell;
using Rodaje.App.Views.Analysis;
using Rodaje.App.Views.Shared;

namespace Rodaje.App.Views.Voice;

/// <summary>
/// «Texto a voz»: texto escrito, pegado o tomado del clip de texto o subtítulo seleccionado; idioma, voz, velocidad, tono
/// y pausas; «Escuchar» sin tocar el proyecto e «Insertar en el cursor» en un paso del historial. Con un clip de voz
/// generada seleccionado se abre con sus ajustes y ofrece «Regenerar» (solo si cambió algo que se oye). Al cerrarlo mientras
/// lee las voces o genera, la barra de avisos dice «Cancelando…» hasta que el módulo lo confirma (<see cref="DialogWork"/>).
/// </summary>
internal static class VoiceDialog
{
    private static VoiceSettings _last = new("");

    public static async Task ShowAsync(EditorServices services, LongActionScope? scope = null)
    {
        var labels = new VoiceText(UiText.Current);
        string title = labels.Get("Title");
        EditorSession session = services.Session;
        if (services.Shell.XamlRoot is not { } root)
        {
            return;
        }

        IVoiceSynthesizer synth = services.Modules is { } modules ? new ModuleVoiceSynthesizer(modules) : new MissingSynthesizer();
        if (!synth.IsInstalled)
        {
            session.Notify(NotificationSeverity.Informational, title, labels.Get("NotInstalled"));
            return;
        }

        (Core.Model.Clip Clip, VoiceSettings Settings)? existing = session.SelectedGeneratedVoice();
        VoiceSettings start = existing?.Settings ?? (_last with { Text = session.SelectedClipText() ?? _last.Text });

        var panel = new StackPanel { Spacing = 4, Width = AnalysisUi.PreviewWidth };
        var text = new TextBox
        {
            Text = start.Text,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Height = 120,
            PlaceholderText = labels.Get("Placeholder"),
        };
        AutomationProperties.SetName(text, labels.Get("Script"));
        ScrollViewer.SetVerticalScrollBarVisibility(text, ScrollBarVisibility.Auto);
        panel.Children.Add(text);
        var fromClip = new HyperlinkButton { Content = labels.Get("FromClip"), IsEnabled = session.SelectedClipText() is not null, Padding = new Thickness(0) };
        fromClip.Click += (_, _) => text.Text = session.SelectedClipText() ?? text.Text;
        panel.Children.Add(fromClip);

        // Los desplegables llevan textos y se elige por posición: mostrar una propiedad del elemento enlaza por reflexión, que con Native AOT
        // no encuentra la propiedad de un record de C# y deja los elementos en blanco.
        // Desactivados hasta tener las voces: llenarlos con la lista abierta cierra WinUI (tarea 91).
        var language = new ComboBox { Header = labels.Get("Language"), Width = AnalysisUi.PreviewWidth, IsEnabled = false };
        var voice = new ComboBox { Header = labels.Get("Speaker"), Width = AnalysisUi.PreviewWidth, IsEnabled = false };
        VoiceLanguage[] langs = [];
        VoiceInfo[] choices = [];
        panel.Children.Add(language);
        panel.Children.Add(voice);

        Slider speed = VoiceSlider("Speed", VoiceSettings.MinSpeed, VoiceSettings.MaxSpeed, start.Speed, 0.05, labels.Speed);
        Slider pitch = VoiceSlider("Pitch", -VoiceSettings.MaxPitch, VoiceSettings.MaxPitch, start.Pitch, 0.5, labels.Pitch);
        Slider sentencePause = VoiceSlider("SentencePause", 0, 2, start.SentencePause, 0.05, labels.Seconds);
        Slider commaPause = VoiceSlider("CommaPause", 0, 1, start.CommaPause, 0.05, labels.Seconds);

        var listen = new Button { Content = labels.Get("Listen"), IsEnabled = false };
        var busy = new OperationProgressView { Width = AnalysisUi.PreviewWidth - 20, ShowMessage = false, ShowCancel = false };
        var status = new TextBlock { Text = labels.Get("Loading"), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Width = 330 };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 8, 0, 0) };
        row.Children.Add(listen);
        row.Children.Add(status);
        panel.Children.Add(row);
        panel.Children.Add(busy);
        var advice = new Shared.AiAdvicePanel();
        panel.Children.Add(advice.Panel);
        if (synth is ModuleVoiceSynthesizer estimating)
        {
            void UpdateEstimate()
            {
                if (estimating.EstimateWithPlan(text.Text) is { } estimate)
                {
                    advice.ShowText(labels.Advice(estimate.Estimate, estimate.Threads));
                }
                else
                {
                    advice.ShowText(null);
                }
            }

            UpdateEstimate();
            text.TextChanged += (_, _) => UpdateEstimate();
        }
        else
        {
            advice.ShowText(null);
        }

        var saveIn = new GeneratedFolderRow(services);
        panel.Children.Add(saveIn.Element);

        ContentDialog dialog = AnalysisUi.Dialog(root, title, labels.Get(existing is null ? "Insert" : "Regenerate"), panel);
        dialog.CloseButtonText = labels.Get("Cancel");
        if (existing is not null)
        {
            dialog.SecondaryButtonText = labels.Get("InsertNew");
        }

        VoiceCatalog catalog = VoiceCatalog.Empty;
        (VoiceSettings Settings, SynthesizedVoice Voice)? made = null;
        using var player = new VoicePreviewPlayer();
        using var work = new DialogWork();
        bool generating = false;
        int plays = 0;

        VoiceSettings Current() => new(
            text.Text,
            Chosen(language, langs)?.Id ?? start.Language,
            Chosen(voice, choices)?.Id ?? start.Voice,
            speed.Value, pitch.Value, sentencePause.Value, commaPause.Value);

        void Refresh()
        {
            bool ready = !generating && catalog.Voices.Count > 0 && Chosen(voice, choices) is not null && !string.IsNullOrWhiteSpace(text.Text);
            listen.IsEnabled = ready || player.IsPlaying;
            dialog.IsPrimaryButtonEnabled = ready && (existing is null || existing.Value.Settings.SoundsDifferent(Current()));
            dialog.IsSecondaryButtonEnabled = ready;
        }

        void FillVoices()
        {
            if (Chosen(language, langs) is not { } lang)
            {
                return;
            }

            string wanted = Chosen(voice, choices)?.Id ?? start.Voice;
            choices = [.. catalog.VoicesFor(lang.Id)];
            voice.ItemsSource = choices.Select(labels.Speaker).ToArray();
            voice.SelectedIndex = choices.Length == 0 ? -1 : Math.Max(0, Array.FindIndex(choices, c => c.Id == wanted));
        }

        // Hasta que el trabajo de módulo exista (o si no lo hay), un avance propio con lo que lleva; luego, el del trabajo.
        void ShowBusy(string message)
        {
            var own = new OperationProgress();
            own.Report(null, message);
            busy.Operation = own;
        }

        void Adopt(ModuleJob job)
        {
            busy.Operation = job.Operation;
            scope?.Follow(job.Operation);
        }

        Task<SynthesizedVoice?> Generate() => work.Track(GenerateAsync());

        async Task<SynthesizedVoice?> GenerateAsync()
        {
            VoiceSettings wanted = Current().Clamped();
            if (made is { } m && !m.Settings.SoundsDifferent(wanted))
            {
                return m.Voice;
            }

            generating = true;
            string running = labels.Get("Generating");
            ShowBusy(running);
            status.Text = running;
            scope?.Report(null, running);
            Refresh();
            try
            {
                Task<SynthesizedVoice> call;
                using (ModuleJobList.CaptureNext(Adopt))
                {
                    call = synth.SynthesizeAsync(wanted, title, work.Token);
                }

                SynthesizedVoice v = await call;
                made = (wanted, v);
                status.Text = labels.Ready(v.Seconds);
                return v;
            }
            catch (OperationCanceledException)
            {
                status.Text = labels.Get("Cancelled");
                return null;
            }
#pragma warning disable CA1031 // Un fallo del módulo se explica en el diálogo; el proyecto no cambia.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                status.Text = labels.Failure(ex, readingVoices: false);
                if (ex is not VoiceException)
                {
                    UiTask.Report(ex, notify: false);
                }

                return null;
            }
            finally
            {
                generating = false;
                busy.Operation = null;
                Refresh();
            }
        }

        text.TextChanged += (_, _) => Refresh();
        language.SelectionChanged += (_, _) => { FillVoices(); Refresh(); };
        voice.SelectionChanged += (_, _) => Refresh();
        foreach (Slider s in (Slider[])[speed, pitch, sentencePause, commaPause])
        {
            s.ValueChanged += (_, _) => Refresh();
        }

        listen.Click += (_, _) => UiTask.Run(async () =>
        {
            if (player.IsPlaying)
            {
                plays++;
                player.Stop();
                listen.Content = labels.Get("Listen");
                Refresh();
                return;
            }

            if (await Generate() is { } v)
            {
                services.Player.Pause();
                player.Play(v);
                if (player.Problem is { } problem)
                {
                    status.Text = labels.Format("NoPreview", problem);
                }

                listen.Content = labels.Get("Stop");
                int play = ++plays;
                await Task.Delay(TimeSpan.FromSeconds(v.Seconds + 0.3));
                if (play == plays)
                {
                    player.Stop();
                    listen.Content = labels.Get("Listen");
                    Refresh();
                }
            }
        });

        // Insertar o regenerar espera a la voz dentro del diálogo; si falla, el diálogo queda abierto con el motivo.
        SynthesizedVoice? chosen = null;
        async Task AcceptAsync(ContentDialogButtonClickEventArgs args)
        {
            ContentDialogButtonClickDeferral deferral = args.GetDeferral();
            try
            {
                chosen = await Generate();
                args.Cancel = chosen is null;
            }
#pragma warning disable CA1031 // Lo inesperado se informa y el diálogo sigue abierto.
            catch (Exception ex) when (UiTask.Report(ex))
#pragma warning restore CA1031
            {
                args.Cancel = true;
            }
            finally
            {
                deferral.Complete();
            }
        }

        // La espera (GetDeferral) se pide dentro del evento, antes del primer await.
        dialog.PrimaryButtonClick += (_, args) => UiTask.Run(AcceptAsync(args));
        dialog.SecondaryButtonClick += (_, args) => UiTask.Run(AcceptAsync(args));
        UiTask.Run(work.Track(LoadVoices()));

        ContentDialogResult? answer = await DialogGate.ShowAsync(dialog);
        player.Stop();
        await work.CloseAsync(services.LongActions, title, scope);
        if (answer is not (ContentDialogResult.Primary or ContentDialogResult.Secondary) || chosen is null || made is not { } done)
        {
            return;
        }

        _last = done.Settings;
        string folder = GeneratedMedia.Folder(session.FilePath, services.Settings.Current.GeneratedMediaFolder);
        string wav;
        try
        {
            folder = saveIn.Folder;
            wav = await Task.Run(() => VoiceFiles.Save(folder, done.Settings, chosen));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            session.Notify(NotificationSeverity.Error, labels.Get("SaveFailed"), labels.Format("SaveDetails", folder, ex.Message));
            return;
        }

        if (answer == ContentDialogResult.Primary && existing is { } e)
        {
            session.ReplaceGeneratedVoice(e.Clip.Id, wav, done.Settings, chosen.Samples.Length, chosen.SampleRate);
        }
        else
        {
            session.InsertGeneratedVoice(wav, done.Settings, chosen.Samples.Length, chosen.SampleRate);
        }

        // Leer las voces arranca el módulo (hasta 30 s en frío): el círculo se mueve mientras tanto.
        async Task LoadVoices()
        {
            ShowBusy(labels.Get("Loading"));
            try
            {
                await ReadVoices();
            }
            finally
            {
                if (!generating)
                {
                    busy.Operation = null;
                }
            }
        }

        async Task ReadVoices()
        {
            try
            {
                Task<VoiceCatalog> call;
                using (ModuleJobList.CaptureNext(Adopt))
                {
                    call = synth.GetVoicesAsync(work.Token);
                }

                catalog = await call;
            }
            catch (OperationCanceledException)
            {
                return;
            }
#pragma warning disable CA1031 // Sin voces el diálogo explica el motivo y no deja generar.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                status.Text = labels.Failure(ex, readingVoices: true);
                return;
            }

            if (catalog.Voices.Count == 0)
            {
                status.Text = labels.Get("NoVoices");
                return;
            }

            langs = [.. catalog.Languages.Where(l => catalog.VoicesFor(l.Id).Count > 0)];
            language.ItemsSource = langs.Select(labels.Language).ToArray();
            language.SelectedIndex = langs.Length == 0 ? -1 : Math.Max(0, Array.FindIndex(langs, l => l.Id == start.Language));
            FillVoices();
            language.IsEnabled = voice.IsEnabled = true;
            status.Text = existing is null ? "" : labels.Get("RegenerateHint");
            Refresh();
        }

        Slider VoiceSlider(string key, double min, double max, double value, double step, Func<double, string> format)
        {
            string label = labels.Get(key);
            Slider slider = AnalysisUi.Slider(panel, label, min, max, value, step, format, () => { });
            AutomationProperties.SetName(slider, label);
            return slider;
        }
    }

    /// <summary>El elemento elegido en un desplegable de textos hecho con <paramref name="items"/>, o null si no hay.</summary>
    private static T? Chosen<T>(ComboBox box, T[] items)
        where T : class =>
        box.SelectedIndex >= 0 && box.SelectedIndex < items.Length ? items[box.SelectedIndex] : null;

    private sealed class MissingSynthesizer : IVoiceSynthesizer
    {
        public bool IsInstalled => false;

        public Task<VoiceCatalog> GetVoicesAsync(CancellationToken cancellationToken) => Task.FromResult(VoiceCatalog.Empty);

        public Task<SynthesizedVoice> SynthesizeAsync(VoiceSettings settings, string title, CancellationToken cancellationToken) =>
            throw new VoiceException(VoiceFailure.NotInstalled, ModuleVoiceSynthesizer.NotInstalled);
    }
}
