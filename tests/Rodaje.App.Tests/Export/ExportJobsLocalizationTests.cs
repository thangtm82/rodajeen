using Rodaje.App.Localization;
using Rodaje.App.Tests.Support;
using Rodaje.App.Views.Export;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;
using Rodaje.Export;
using Rodaje.Media.Export;
using Rodaje.Media.Video;
using Rodaje.Render.Export;

namespace Rodaje.App.Tests.Export;

public sealed class ExportJobsLocalizationTests
{
    [Theory]
    [InlineData("en", "Queue position 2 · queue paused", "Pass 2 of 3", "Completed in", "(measured)", "Export again")]
    [InlineData("es", "En cola · posición 2 · la cola está en pausa", "Pasada 2 de 3", "Terminado en", "(medidos)", "Volver a exportar")]
    public void QueueAndCompletionUseUiLocaleWithoutChangingOutput(string language, string queued, string pass,
        string completed, string measured, string retry)
    {
        var text = new UiText(language);
        var elapsed = TimeSpan.FromSeconds(65);
        var progress = new ExportProgress(ExportJobState.Encoding, 12, 60, 124.9, elapsed, null, 0, Pass: 2, PassCount: 3);
        const string filename = "Tấm bia bạc {0}.mp4";
        const string rawDiagnostic = "backend braces {foo} · 1.25";
        Assert.Equal(queued, ExportJobsText.QueuePosition(text, 2, paused: true));
        Assert.Equal(pass, ExportJobsText.State(text, progress));
        Assert.Equal("Pasada 2 de 3", ExportText.State(progress)); // Unchanged collaboration protocol.
        Assert.Equal(retry, text.Get("Export.Jobs.Retry"));
        Assert.Equal(rawDiagnostic, ExportJobsText.Measurement(text, null, rawDiagnostic));
        Assert.Null(ExportJobsText.Measurement(text, null, null));

        var light = new ContentLight(1015, 276);
        string detail = ExportJobsText.Measurement(text, light, rawDiagnostic)!;
        Assert.Equal("MaxCLL 1015 nits · MaxFALL 276 nits " + measured, detail);
        string status = ExportJobsText.Status(text, progress with { State = ExportJobState.Completed }, detail);
        Assert.Equal(completed + " 1 min 05 s · " + detail, status);
        string announcement = ExportJobsText.Completion(text, filename, elapsed, detail);
        Assert.Contains(filename, announcement, StringComparison.Ordinal);
        Assert.Contains("1 min 05 s", announcement, StringComparison.Ordinal);
        Assert.Contains(detail, announcement, StringComparison.Ordinal);
        Assert.DoesNotContain(rawDiagnostic, announcement, StringComparison.Ordinal);
        Assert.DoesNotContain(detail, ExportJobsText.Completion(text, filename, elapsed, null), StringComparison.Ordinal);
        Assert.Equal(Enum.GetValues<ExportJobState>().Length,
            Enum.GetValues<ExportJobState>().Select(state => ExportJobsText.State(text, progress with { State = state }))
                .Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void ReleasedCompletedRowKeepsTypedHdrMeasurements()
    {
        var request = new ExportRequest(ExportTestData.Project(), "sec", "Tấm bia bạc.mp4", ExportPresets.Vertical.Settings);
        var job = new CompletedJob(request);
        var entry = new ExportEntry(request, continueWithoutMissing: false) { Job = job };

        entry.Release();

        Assert.True(job.Disposed);
        Assert.True(entry.IsReleased);
        Assert.Empty(entry.Request.Project.Sequences);
        IExportJob summary = Assert.IsAssignableFrom<IExportJob>(entry.Job);
        Assert.Equal(job.MeasuredLight, summary.MeasuredLight);
        Assert.Equal(job.MeasuredNote, summary.MeasuredNote);
        Assert.Equal(request.OutputPath, summary.Request.OutputPath);
    }

    [Theory]
    [InlineData("en", "Canceled")]
    [InlineData("es", "Cancelado")]
    public void LocalizedCanceledRowRetryKeepsRequestAndChoosesTheMatchingSequence(string language, string canceled) => UiThread.Run(async () =>
    {
        var runner = new SimulatedExportRunner { FramesPerSecond = 20, Step = TimeSpan.FromMilliseconds(10) };
        using var list = new ExportJobList(runner, SynchronizationContext.Current);
        Project snapshot = ExportTestData.Project();
        snapshot.Id = "proj";
        var request = new ExportRequest(snapshot, "sec", Path.Combine(Path.GetTempPath(), "Tấm bia bạc {1}.mp4"),
            ExportPresets.Vertical.Settings, new ExportRange(Time.FromSeconds(2), Time.FromSeconds(4)));
        ExportEntry canceledJob = list.Enqueue(request, continueWithoutMissing: true);
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        list.Finished += (_, _) => finished.TrySetResult();
        list.Cancel(canceledJob);
        await finished.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(canceled, ExportJobsText.Status(new UiText(language), canceledJob.Progress, null));
        Project edited = snapshot.Clone();
        edited.Sequences[0].Name = "Tấm bia bạc mới";
        edited.Sequences.Insert(0, new Sequence { Id = "not-requested", Name = "Another sequence" });
        list.IsPaused = true;
        Project wrongSequence = edited.Clone();
        wrongSequence.Sequences.RemoveAt(1);
        ExportEntry fallback = list.Retry(canceledJob, current: wrongSequence);
        Assert.Same(snapshot, fallback.Request.Project);
        Assert.Same(canceledJob, list.Retry(canceledJob, current: edited));
        Assert.Same(fallback, Assert.Single(list.Entries));

        // Use another canceled row to exercise the current project path; the runner never writes files.
        list.Cancel(fallback);
        list.IsPaused = false;
        ExportEntry next = list.Enqueue(request, continueWithoutMissing: true);
        var secondFinished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        list.Finished += (_, _) => secondFinished.TrySetResult();
        list.Cancel(next);
        await secondFinished.Task.WaitAsync(TimeSpan.FromSeconds(10));
        list.IsPaused = true;

        ExportEntry retry = list.Retry(next, current: edited);
        Assert.Equal(1, list.QueuePosition(retry));
        Assert.Equal(request.OutputPath, retry.OutputPath);
        Assert.Equal(request.Range, retry.Request.Range);
        Assert.Same(request.Settings, retry.Request.Settings);
        Assert.True(retry.ContinueWithoutMissing);
        Assert.Equal("sec", retry.Request.SequenceId);
        Assert.Equal("Tấm bia bạc mới", retry.Request.Project.GetSequence("sec").Name);
        Assert.NotSame(edited, retry.Request.Project);
    });

    private sealed class CompletedJob(ExportRequest request) : IExportJob
    {
        public ExportRequest Request { get; } = request;

        public ExportProgress Progress => new(ExportJobState.Completed, 60, 60, 30, TimeSpan.FromSeconds(2), null, 1);

        public ExportException? Failure => null;

        public BgraImage? Thumbnail => null;

        public event EventHandler? Changed
        {
            add { }
            remove { }
        }

        public Task Completion => Task.CompletedTask;

        public ContentLight? MeasuredLight => new ContentLight(1015, 276);

        public string? MeasuredNote => "raw summary";

        public bool Disposed { get; private set; }

        public void Cancel() { }

        public void Dispose() => Disposed = true;
    }

}
