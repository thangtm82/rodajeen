using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Voice;
using Rodaje.App.Tests.Support;
using Rodaje.App.Views.Voice;
using Rodaje.Core.Model;
using Rodaje.Core.Serialization;
using Rodaje.Audio.Capture;
using Rodaje.Core.Timing;
using Rodaje.Engine.Recording;

namespace Rodaje.App.Tests.Voice;

/// <summary>
/// El diálogo de la voz en off sin WinUI: el temporizador para en cuanto el grabador falla y, al cerrar, el WAV que no
/// entra en la línea de tiempo se borra, también si <c>Finish</c> falló (disco lleno) y no hay toma.
/// </summary>
public sealed class VoiceOverStepsTests : IDisposable
{
    private const int Rate = 48_000;
    private readonly string _folder = Directory.CreateTempSubdirectory("rodaje-voz-pasos-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void La_cuenta_atras_cuenta_un_segundo_cada_diez_ticks_y_empieza_a_grabar_en_cero()
    {
        VoiceOverTickState state = VoiceOverTickState.Countdown(3);
        var shown = new List<int>();
        var actions = new List<VoiceOverTickAction>();
        for (int i = 0; i < 30; i++)
        {
            (state, VoiceOverTickAction action) = VoiceOverSteps.Tick(state, failed: false);
            actions.Add(action);
            if (action == VoiceOverTickAction.Countdown)
            {
                shown.Add(state.Remaining);
            }
        }

        Assert.Equal([2, 1], shown);
        Assert.Equal(27, actions.Count(a => a == VoiceOverTickAction.Wait));
        Assert.Equal(VoiceOverTickAction.StartRecording, actions[^1]);
        Assert.True(state.Recording);
        Assert.Equal(VoiceOverTickAction.Update, VoiceOverSteps.Tick(state, failed: false).Action);
    }

    [Fact]
    public void Grabando_un_error_de_escritura_para_en_el_tick_siguiente()
    {
        VoiceOverTickState state = new(30, 0, Recording: true);
        for (int i = 0; i < 5; i++)
        {
            (state, VoiceOverTickAction action) = VoiceOverSteps.Tick(state, failed: false);
            Assert.Equal(VoiceOverTickAction.Update, action);
        }

        Assert.Equal(VoiceOverTickAction.Stop, VoiceOverSteps.Tick(state, failed: true).Action);
    }

    [Fact]
    public void En_la_cuenta_atras_no_se_mira_el_error_porque_el_grabador_no_empezo()
    {
        VoiceOverTickState state = VoiceOverTickState.Countdown(3);
        for (int i = 0; i < 29; i++)
        {
            (state, VoiceOverTickAction action) = VoiceOverSteps.Tick(state, failed: true);
            Assert.NotEqual(VoiceOverTickAction.Stop, action);
        }

        Assert.Equal(VoiceOverTickAction.StartRecording, VoiceOverSteps.Tick(state, failed: true).Action);
    }

    [Theory]
    [InlineData(VoiceOverOutcome.Discard, true)]
    [InlineData(VoiceOverOutcome.ReportFailure, true)]
    [InlineData(VoiceOverOutcome.Empty, true)]
    [InlineData(VoiceOverOutcome.Insert, false)]
    public void Solo_la_toma_que_entra_en_la_linea_de_tiempo_se_queda(VoiceOverOutcome outcome, bool deleted)
    {
        string path = Path.Combine(_folder, "toma.wav");
        Assert.Equal(deleted ? path : null, VoiceOverSteps.FileToDelete(outcome, path));
    }

    [Theory]
    [InlineData(false, VoiceOverOutcome.ReportFailure)]
    [InlineData(true, VoiceOverOutcome.Discard)]
    public void Si_Finish_falla_se_borra_el_WAV_parcial_tras_soltarlo(bool cancelled, VoiceOverOutcome expected)
    {
        string path = Path.Combine(_folder, "toma.wav");
        var capture = new FakeCapture();
        var recorder = new VoiceOverRecorder(capture, path, Time.Zero, _ => Time.Zero);
        recorder.Begin();
        capture.Push(new float[4800]);
        Assert.True(File.Exists(path));
        var diskFull = new IOException("No queda espacio en el disco.");

        VoiceOverClosed closed = VoiceOverSteps.Close(cancelled, recorder.Path, () =>
        {
            // Como con el disco lleno: el grabador ya creó y escribió el WAV, y Finish lanza sin dar toma.
            recorder.Finish();
            throw diskFull;
        }, recorder.Dispose, File.Delete);

        Assert.Equal(expected, closed.Outcome);
        Assert.Null(closed.Take);
        Assert.Same(diskFull, closed.Failure);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void Una_toma_sin_muestras_se_borra_y_una_con_muestras_se_queda()
    {
        string empty = Path.Combine(_folder, "vacia.wav");
        var silent = new VoiceOverRecorder(new FakeCapture(), empty, Time.Zero, _ => null);
        VoiceOverClosed closed = VoiceOverSteps.Close(false, silent.Path, silent.Finish, silent.Dispose, File.Delete);
        Assert.Equal(VoiceOverOutcome.Empty, closed.Outcome);
        Assert.False(File.Exists(empty));

        string full = Path.Combine(_folder, "llena.wav");
        var capture = new FakeCapture();
        var recorder = new VoiceOverRecorder(capture, full, Time.Zero, _ => Time.Zero);
        recorder.Begin();
        capture.Push(new float[4800]);
        closed = VoiceOverSteps.Close(false, recorder.Path, recorder.Finish, recorder.Dispose, File.Delete);
        Assert.Equal(VoiceOverOutcome.Insert, closed.Outcome);
        Assert.Equal(4800, closed.Take!.Frames);
        Assert.True(File.Exists(full));
    }

    [Fact]
    public void Se_borra_despues_de_soltar_el_archivo()
    {
        var calls = new List<string>();
        VoiceOverSteps.Close(false, "toma.wav", () => throw new IOException("lleno"), () => calls.Add("dispose"), p => calls.Add("delete " + p));
        Assert.Equal(["dispose", "delete toma.wav"], calls);
    }

    [Theory]
    [InlineData("en", "00:08.2", "Cancel", "Stop", "Giọng thử {0} (default)", "Record voice-over")]
    [InlineData("es", "00:08,2", "Cancelar", "Detener", "Giọng thử {0} (predeterminado)", "Grabar voz en off")]
    public void CountDownCancelAndStopKeepTheirDistinctOutcomes(
        string language, string clock, string cancel, string stop, string deviceLabel, string history) => UiThread.Run(async () =>
    {
        var ui = new UiText(language);
        var label = new VoiceOverText(ui);
        Time start = Time.FromSeconds(8.2);
        Assert.Equal(clock, label.Clock(start));
        Assert.Contains(clock, label.Setup(start, 3), StringComparison.Ordinal);
        string device = "Giọng thử {0}";
        Assert.Equal(deviceLabel, label.Device(new AudioCaptureDevice("stable-id", device, IsDefault: true)));
        Assert.Equal(device, label.Device(new AudioCaptureDevice("stable-id", device, IsDefault: false)));

        var playback = new FakePlayback();
        var session = new EditorSession(playback, new FakeProber(), new FakeDialogs(), new SequentialIdGenerator());
        Assert.True(await session.SaveAsAsync(Path.Combine(_folder, "Giọng thử")));
        string originalFile = session.FilePath!;
        string assets = GeneratedMedia.Ensure(originalFile, null);
        Assert.Equal(Path.Combine(_folder, "Giọng thử.medios"), assets);
        string before = ProjectSerializer.Serialize(session.Project);
        string target = session.Sequence.AudioTracks[0].Id;

        var countdown = VoiceOverTickState.Countdown(3);
        for (int i = 0; i < 29; i++)
        {
            (countdown, _) = VoiceOverSteps.Tick(countdown, failed: false);
        }

        Assert.False(countdown.Recording);
        Assert.Equal(cancel, label.CloseLabel(countdown.Recording));
        var pending = new VoiceOverRecorder(new FakeCapture(), Path.Combine(assets, "voz-en-off-cancel.wav"), start, _ => start);
        Assert.True(File.Exists(pending.Path));
        VoiceOverClosed discard = VoiceOverSteps.Close(!countdown.Recording, pending.Path, pending.Finish, pending.Dispose, File.Delete);
        Assert.Equal(VoiceOverOutcome.Discard, discard.Outcome);
        Assert.False(File.Exists(pending.Path));
        Assert.Equal(before, ProjectSerializer.Serialize(session.Project));

        (countdown, VoiceOverTickAction action) = VoiceOverSteps.Tick(countdown, failed: false);
        Assert.Equal(VoiceOverTickAction.StartRecording, action);
        Assert.Equal(stop, label.CloseLabel(countdown.Recording));
        playback.Reload(VoiceOverSteps.MonitoringProject(session.Project, session.SequenceId, target));
        Assert.True(playback.Reloads[^1].GetSequence(session.SequenceId).GetTrack(target).Muted);
        Assert.Equal(before, ProjectSerializer.Serialize(session.Project));

        var capture = new FakeCapture();
        var recorder = new VoiceOverRecorder(capture, Path.Combine(assets, "voz-en-off-toma.wav"), start, _ => start);
        recorder.Begin();
        capture.Push(new float[4800]);
        VoiceOverClosed closed = VoiceOverSteps.Close(!countdown.Recording, recorder.Path, recorder.Finish, recorder.Dispose, File.Delete);
        playback.Reload(VoiceOverSteps.MonitoringProject(session.Project, session.SequenceId, mutedTrackId: null));
        Assert.False(playback.Reloads[^1].GetSequence(session.SequenceId).GetTrack(target).Muted);
        Assert.Equal(VoiceOverOutcome.Insert, closed.Outcome);
        VoiceOverTake take = Assert.IsType<VoiceOverTake>(closed.Take);
        Assert.True(File.Exists(take.Path));
        Assert.Equal(4800, take.Frames);
        Assert.Contains(take.Path, label.Format("Retained", take.Path), StringComparison.Ordinal);
        // Closing retained the WAV even before the editor has attempted insertion.
        int steps = session.History.Count;
        Assert.True(session.InsertVoiceOver(take.Path, take.Frames, take.SampleRate, take.Start, target));
        Assert.Equal(steps + 1, session.History.Count);
        var inserted = session.Sequence.GetClip(Assert.Single(session.SelectedClipIds));
        Assert.Equal(target, inserted.Track.Id);
        Assert.False(inserted.Track.Muted);
        Assert.Equal((start, start + Time.FromSamples(4800, Rate)), (inserted.Clip.Start, inserted.Clip.End));
        HistoryEntry entry = Assert.Single(session.HistoryEntries, e => e.IsCurrent);
        Assert.Equal("Grabar voz en off", entry.Description);
        Assert.Equal(history, entry.Display(ui));
        Assert.True(session.Undo());
        Assert.Equal(before, ProjectSerializer.Serialize(session.Project));
        Assert.True(File.Exists(take.Path));

        Assert.True(session.Redo());
        Assert.True(await session.SaveAsync());
        string moved = Path.Combine(_folder, "Save As");
        Directory.CreateDirectory(moved);
        Assert.True(await session.SaveAsAsync(Path.Combine(moved, "Giọng thử")));
        Assert.Equal(take.Path, Assert.Single(session.Project.Media).Path);
        Assert.False(Directory.Exists(GeneratedMedia.Folder(session.FilePath, null)));

        // Save As alone is not portable. Copy the original project and its sibling media as a fixture.
        string preview = Path.Combine(_folder, "Preview");
        Directory.CreateDirectory(preview);
        string copiedProject = Path.Combine(preview, Path.GetFileName(originalFile));
        File.Copy(originalFile, copiedProject);
        string copiedAssets = GeneratedMedia.Ensure(copiedProject, null);
        string copiedWav = Path.Combine(copiedAssets, Path.GetFileName(take.Path));
        File.Copy(take.Path, copiedWav);
        Assert.True(await session.OpenProjectAsync(copiedProject));
        Assert.Equal(copiedWav, Assert.Single(session.Project.Media).Path);
    });

    private sealed class FakeCapture : IAudioCapture
    {
        private CapturePacketHandler? _handler;
        private long _qpc;

        public int SampleRate => Rate;

        public string DeviceName => "Micrófono de prueba";

        public void StartCapture(CapturePacketHandler handler) => _handler = handler;

        public void Push(float[] samples)
        {
            _handler?.Invoke(samples, _qpc, false);
            _qpc += samples.Length * 10_000_000L / Rate;
        }

        public void StopCapture() => _handler = null;

        public void Dispose()
        {
        }
    }
}
