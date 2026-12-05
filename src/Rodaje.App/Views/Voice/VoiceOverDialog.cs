using System.Globalization;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Voice;
using Rodaje.App.Shell;
using Rodaje.App.Theme;
using Rodaje.App.Views.Analysis;
using Rodaje.Audio;
using Rodaje.Audio.Capture;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;
using Rodaje.Engine.Recording;

namespace Rodaje.App.Views.Voice;

/// <summary>
/// «Grabar voz en off»: elige el micrófono y la pista, cuenta atrás y graba en el cursor mientras suena el resto de la
/// línea de tiempo (con la pista destino en silencio, si se pide). Al detener, la toma entra como clip en un paso.
/// </summary>
internal static class VoiceOverDialog
{
    private const int CountdownSeconds = 3;
    private const string NewTrack = "\u0001nueva";

    private static string? _lastDevice;
    private static bool _muteTarget = true;

    public static async Task ShowAsync(EditorServices services, string? trackId = null)
    {
        var labels = new VoiceOverText(UiText.Current);
        EditorSession session = services.Session;
        if (services.Shell.XamlRoot is not { } root || DialogGate.IsOpen)
        {
            return;
        }

        IReadOnlyList<AudioCaptureDevice> devices = await Task.Run(AudioCapture.ListDevices);
        if (devices.Count == 0)
        {
            session.Notify(NotificationSeverity.Warning, labels.Get("Title"),
                labels.Get(OperatingSystem.IsWindows() ? "NoMicrophoneWindows" : "NoMicrophone"));
            return;
        }

        var panel = new StackPanel { Spacing = 8, Width = AnalysisUi.PreviewWidth };
        var microphone = new ComboBox { Header = labels.Get("Microphone"), HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (AudioCaptureDevice device in devices)
        {
            microphone.Items.Add(new ComboBoxItem { Content = labels.Device(device), Tag = device.Id });
        }

        microphone.SelectedIndex = Math.Max(0, devices.ToList().FindIndex(d => d.Id == _lastDevice));
        panel.Children.Add(microphone);

        var track = new ComboBox { Header = labels.Get("Track"), HorizontalAlignment = HorizontalAlignment.Stretch };
        track.Items.Add(new ComboBoxItem { Content = labels.Format("NewTrack", EditorSession.VoiceOverTrackName), Tag = NewTrack });
        foreach (Track t in session.Sequence.AudioTracks.Where(t => !t.Locked))
        {
            track.Items.Add(new ComboBoxItem { Content = t.Name, Tag = t.Id });
        }

        track.SelectedIndex = Math.Max(0, track.Items.Cast<ComboBoxItem>().ToList().FindIndex(i => (string)i.Tag == trackId));
        panel.Children.Add(track);
        var mute = new CheckBox { Content = labels.Get("MuteTarget"), IsChecked = _muteTarget };
        panel.Children.Add(mute);
        panel.Children.Add(new TextBlock
        {
            Text = labels.Setup(session.EditPosition, CountdownSeconds),
            TextWrapping = TextWrapping.Wrap,
            Style = (Style)Application.Current.Resources["CaptionTextStyle"],
        });

        // Device and track are already selected; the generic analysis dialog otherwise starts disabled.
        ContentDialog setup = AnalysisUi.Dialog(root, labels.Get("Title"), labels.Get("Record"), panel, AnalysisApplyPhase.Ready);
        setup.CloseButtonText = labels.CloseLabel(recording: false);
        if (await DialogGate.ShowAsync(setup) != ContentDialogResult.Primary)
        {
            return;
        }

        _lastDevice = (microphone.SelectedItem as ComboBoxItem)?.Tag as string;
        _muteTarget = mute.IsChecked == true;
        string? target = (track.SelectedItem as ComboBoxItem)?.Tag as string is { } tag && tag != NewTrack ? tag : null;
        await RecordAsync(services, root, _lastDevice, target, _muteTarget && target is not null);
    }

    private static async Task RecordAsync(EditorServices services, XamlRoot root, string? deviceId, string? trackId, bool muteTarget)
    {
        var labels = new VoiceOverText(UiText.Current);
        EditorSession session = services.Session;
        session.Pause();
        Time start = session.EditPosition;
        string folder = GeneratedMedia.Ensure(session.FilePath, services.Settings.Current.GeneratedMediaFolder);
        string path = Path.Combine(folder, "voz-en-off-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".wav");

        VoiceOverRecorder recorder;
        string deviceName;
        try
        {
            IAudioCapture capture = await Task.Run(() => AudioCapture.Open(deviceId));
            deviceName = capture.DeviceName;
            recorder = new VoiceOverRecorder(capture, path, start, qpc => services.Player.HeardPositionAt(qpc, start));
        }
        catch (Exception ex) when (ex is AudioDeviceUnavailableException or IOException or UnauthorizedAccessException)
        {
            session.Notify(NotificationSeverity.Error, labels.Get("OpenFailed"), ex.Message);
            return;
        }

        var status = new TextBlock { FontSize = ThemeResources.Size("DisplayFontSize"), HorizontalAlignment = HorizontalAlignment.Center };
        var level = new ProgressBar { Maximum = 1, Width = AnalysisUi.PreviewWidth, Height = 6 };
        AutomationProperties.SetName(level, labels.Get("InputLevel"));
        var note = new TextBlock { Style = (Style)Application.Current.Resources["CaptionTextStyle"], TextWrapping = TextWrapping.Wrap, Width = AnalysisUi.PreviewWidth };
        var content = new StackPanel { Spacing = 8 };
        content.Children.Add(status);
        content.Children.Add(level);
        content.Children.Add(note);
        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = labels.Get("TakeTitle"),
            Content = content,
            CloseButtonText = labels.CloseLabel(recording: false),
        };

        bool recording = false;
        bool cancelled = false;
        VoiceOverTickState state = VoiceOverTickState.Countdown(CountdownSeconds);
        status.Text = state.Remaining.ToString(CultureInfo.InvariantCulture);
        note.Text = labels.Get("Countdown");
        DispatcherQueueTimer timer = root.Content!.DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(1000 / VoiceOverTickState.TicksPerSecond);
        timer.Tick += (_, _) =>
        {
            (state, VoiceOverTickAction action) = VoiceOverSteps.Tick(state, recorder.Failure is not null);
            switch (action)
            {
                case VoiceOverTickAction.Wait:
                    return;
                case VoiceOverTickAction.Countdown:
                    status.Text = state.Remaining.ToString(CultureInfo.InvariantCulture);
                    return;
                case VoiceOverTickAction.Stop:
                    // El disco se llenó (u otro error de escritura) a mitad de la toma: se para aquí y se avisa al cerrar,
                    // en vez de dejar correr el contador hasta que se pulse «Detener».
                    timer.Stop();
                    dialog.Hide();
                    return;
                case VoiceOverTickAction.StartRecording:
                    recording = true;
                    if (muteTarget && trackId is not null)
                    {
                        services.Player.Reload(VoiceOverSteps.MonitoringProject(session.Project, session.SequenceId, trackId));
                    }

                    recorder.Begin();
                    session.Play();
                    dialog.CloseButtonText = labels.CloseLabel(recording: true);
                    note.Text = labels.Format("Recording", deviceName);
                    break;
                case VoiceOverTickAction.Update:
                    break;
            }

            status.Text = "● " + labels.Clock(recorder.Recorded);
            level.Value = Math.Min(1, Math.Sqrt(recorder.TakePeak()));
        };
        timer.Start();
        dialog.Closing += (_, _) => cancelled = !recording;
        await DialogGate.ShowAsync(dialog);
        timer.Stop();
        session.Pause();
        if (muteTarget)
        {
            services.Player.Reload(VoiceOverSteps.MonitoringProject(session.Project, session.SequenceId, mutedTrackId: null));
        }

        // Lo que no va a la línea de tiempo se borra tras soltar el WAV, también si Finish falló (disco lleno) y no hay
        // toma: el grabador ya había creado el archivo a medias en la carpeta de medios generados.
        VoiceOverClosed closed = VoiceOverSteps.Close(cancelled, recorder.Path, recorder.Finish, recorder.Dispose, TryDelete);
        VoiceOverTake? take = closed.Take;
        switch (closed.Outcome)
        {
            case VoiceOverOutcome.Discard:
                // Cancelada en la cuenta atrás: no se avisa de nada, ni siquiera de un error al cerrar el WAV.
                return;
            case VoiceOverOutcome.ReportFailure:
                session.Notify(NotificationSeverity.Error, labels.Get("SaveFailed"), closed.Failure!.Message);
                return;
            case VoiceOverOutcome.Empty:
                session.Notify(NotificationSeverity.Informational, labels.Get("TakeTitle"), labels.Get("Empty"));
                return;
            case VoiceOverOutcome.Insert:
                break;
        }

        if (!session.InsertVoiceOver(take!.Path, take.Frames, take.SampleRate, take.Start, trackId))
        {
            session.Notify(NotificationSeverity.Warning, labels.Get("TakeTitle"), labels.Format("Retained", take.Path));
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
