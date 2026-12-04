using Rodaje.App.Localization;
using Rodaje.App.Services.Inspector;
using Rodaje.App.Services.Operations;
using Rodaje.App.Services.RenderCache;
using Rodaje.Core.Timing;
using Rodaje.Media.Proxies;

namespace Rodaje.App.Tests.Inspector;

public sealed class JobsLocalizationTests
{
    [Theory]
    [InlineData("en", "Queued", "Generating · 42% · 3.1×", "Canceled", "Ready", "Failed: ", "1 in progress", "2 in progress")]
    [InlineData("es", "En cola", "Generando · 42 % · 3,1x", "Cancelado", "Listo", "Falló: ", "1 en curso", "2 en curso")]
    public static void SameFileNamesStillHaveIndependentProxyJobs(
        string locale, string queued, string generating, string canceled, string ready, string failed, string one, string two)
    {
        var text = new UiText(locale);
        var jobs = new ProxyJobList(text);
        const string file = "Tấm bia bạc {0}.mp4";
        string first = Path.Combine("bản gốc", file);
        string other = Path.Combine("bản sao", file);
        Assert.True(jobs.Apply(new(first, ProxyState.Queued)));
        Assert.True(jobs.Apply(new(other, ProxyState.Queued)));
        Assert.Equal(2, jobs.ActiveCount);
        Assert.Equal(two, JobsText.ProxySummary(text, jobs.ActiveCount, canGenerate: true));
        Assert.Equal((file, first, queued), (jobs.Rows[0].Title, jobs.Rows[0].SourcePath, jobs.Rows[0].Status));
        Assert.Equal((file, other, queued), (jobs.Rows[1].Title, jobs.Rows[1].SourcePath, jobs.Rows[1].Status));
        var operation = jobs.Rows[1].Operation!;
        Assert.Equal(queued, operation.Snapshot().Message);
        var detail = new ProxyProgress(other, ProxyJobPhase.Encoding, 0.42, 42, 100, 3.14, "h264_nvenc");
        Assert.True(jobs.Apply(new(other, ProxyState.Generating, 0.42, Detail: detail)));
        Assert.Equal(generating, jobs.Rows[1].Status);
        Assert.Same(operation, jobs.Rows[1].Operation);

        // The resolver's terminal cancellation update names one full source path, not the displayed filename.
        Assert.True(jobs.Apply(new(first, ProxyState.Recommended)));
        Assert.Equal(canceled, jobs.Rows[0].Status);
        Assert.Equal(one, JobsText.ProxySummary(text, jobs.ActiveCount, canGenerate: true));
        Assert.True(jobs.ClearFinished());
        JobRow remaining = Assert.Single(jobs.Rows);
        Assert.Equal(other, remaining.SourcePath);
        Assert.Equal(generating, remaining.Status);
        Assert.Same(operation, remaining.Operation);
        Assert.False(jobs.ClearFinished());

        Assert.True(jobs.Apply(new(other, ProxyState.Ready, 1)));
        Assert.Equal(ready, Assert.Single(jobs.Rows).Status);
        const string rawDetail = "ffmpeg: Tấm bia {stderr}";
        Assert.True(jobs.Apply(new(first, ProxyState.Failed, Message: rawDetail)));
        Assert.Equal(failed + rawDetail, jobs.Rows[1].Status);
        Assert.True(jobs.Rows[1].IsError);
        Assert.True(jobs.ClearFinished());
        Assert.Empty(jobs.Rows);
    }

    [Theory]
    [InlineData("en", "Cannot generate proxy: ")]
    [InlineData("es", "")]
    public static void UnavailableKeepsTheRawDiagnostic(string locale, string prefix)
    {
        var jobs = new ProxyJobList(new UiText(locale));
        const string path = "Tấm bia bạc.mp4";
        const string diagnostics = "ffmpeg.exe: mã {7}";
        Assert.True(jobs.Apply(new(path, ProxyState.Queued)));
        Assert.True(jobs.Apply(new(path, ProxyState.Unavailable, Message: diagnostics)));
        JobRow row = Assert.Single(jobs.Rows);
        Assert.Equal(prefix + diagnostics, row.Status);
        Assert.True(row.IsError);
        Assert.False(row.IsActive);
    }

    [Theory]
    [InlineData("en", "Calculating from 2.5 s (1 frame) · 1 segment queued · 2 calculated · 1 failed",
        "Calculating from 2.5 s (60 frames) · 3 segments queued · 1 calculated · 2 failed",
        "Paused during playback or while moving the playhead", "Waiting for 3 s without edits or playback",
        "Stopped: cache limit or not enough free disk space", "Nothing pending")]
    [InlineData("es", "Calculando desde 2,5 s (1 cuadro) · 1 trozo en cola · 2 calculados · 1 falló",
        "Calculando desde 2,5 s (60 cuadros) · 3 trozos en cola · 1 calculado · 2 fallaron",
        "En pausa mientras se reproduce o se mueve el cursor", "Espera 3 s sin editar ni reproducir",
        "Parado: el tope del caché o el disco libre no dejan calcular más", "Nada pendiente")]
    public static void RenderCacheFormatsTypedStatesWithoutChangingProgress(
        string locale, string singleSegment, string manySegments, string paused, string waiting, string blocked, string idle)
    {
        var text = new UiText(locale);
        var status = new RenderCacheStatus(RenderCacheState.Working, new RenderCacheWork(75, 1, 1), 0.42, 1, 2, 1);
        Assert.Equal(singleSegment, RenderCacheStatusText.DescribeLocalized(text, status, Rational.Fps30));
        Assert.Equal(manySegments, RenderCacheStatusText.DescribeLocalized(text, status with
        {
            Current = new RenderCacheWork(75, 60, 1),
            Pending = 3,
            Completed = 1,
            Failed = 2,
        }, Rational.Fps30));
        Assert.Equal(0.42, status.Progress);
        RenderCacheWork work = Assert.IsType<RenderCacheWork>(status.Current);
        Assert.Equal((75L, 1), (work.FirstFrame, work.Count));

        var empty = new RenderCacheStatus(RenderCacheState.Idle, null, 0, 0, 0, 0);
        Assert.Equal(idle, RenderCacheStatusText.DescribeLocalized(text, empty, Rational.Fps30));
        Assert.Equal(paused, RenderCacheStatusText.DescribeLocalized(text, empty with { State = RenderCacheState.Paused }, Rational.Fps30));
        Assert.Equal(waiting, RenderCacheStatusText.DescribeLocalized(text, empty with { State = RenderCacheState.Waiting }, Rational.Fps30));
        Assert.Equal(blocked, RenderCacheStatusText.DescribeLocalized(text, empty with { State = RenderCacheState.Blocked }, Rational.Fps30));
    }

    [Theory]
    [InlineData("en", "42%", "Step 2 of 5: Nguồn {0}", "about 4 min left", "Still working; last progress 7 s ago", "elapsed: 9 s")]
    [InlineData("es", "42 %", "Paso 2 de 5: Nguồn {0}", "quedan unos 4 min", "Sigue trabajando; último avance hace 7 s", "lleva 9 s")]
    public static void ProgressLabelsPreserveProducerTextAndTiming(
        string locale, string percent, string phase, string remaining, string stalled, string elapsed)
    {
        const string producerMessage = "ffmpeg: {stderr}";
        var text = new UiText(locale);
        var snapshot = new OperationSnapshot(0.423, 2, 5, "Nguồn {0}", producerMessage, TimeSpan.FromSeconds(9),
            TimeSpan.FromSeconds(7), TimeSpan.FromSeconds(231), IsStalled: true, CanCancel: true,
            IsCancelling: false, IsFinished: false);
        var labels = OperationDisplayText.For(text, snapshot, includeMessage: true);
        Assert.Equal(percent, labels.Percent);
        Assert.Equal(phase + " · " + producerMessage + " · " + remaining, labels.Main);
        Assert.Equal(stalled, labels.Stalled);
        Assert.Equal(phase + " · " + remaining, OperationDisplayText.For(text, snapshot, includeMessage: false).Main);

        var unknown = snapshot with { Fraction = null, Remaining = null };
        Assert.Equal(phase + " · " + elapsed, OperationDisplayText.For(text, unknown, includeMessage: false).Main);
        var cancel = OperationDisplayText.For(text, unknown with { IsCancelling = true }, includeMessage: false);
        Assert.Equal(phase, cancel.Main);
        Assert.Empty(cancel.Stalled);
    }

    [Theory]
    [InlineData(9, "almost done", "queda poco")]
    [InlineData(59, "about 55 s left", "quedan unos 55 s")]
    [InlineData(89, "about 1 min left", "queda cerca de 1 min")]
    [InlineData(90, "about 2 min left", "quedan unos 2 min")]
    [InlineData(3661, "about 1 h 02 min left", "quedan unas 1 h 02 min")]
    public static void EstimatedArrivalUsesTheSameTimeBandsAsBefore(int seconds, string en, string es)
    {
        TimeSpan time = TimeSpan.FromSeconds(seconds);
        var snapshot = new OperationSnapshot(0.25, 0, 0, "", "", TimeSpan.Zero, TimeSpan.Zero, time,
            IsStalled: false, CanCancel: false, IsCancelling: false, IsFinished: false);
        Assert.Equal(en, OperationDisplayText.For(new UiText("en"), snapshot, includeMessage: true).Main);
        Assert.Equal(es, OperationDisplayText.For(new UiText("es"), snapshot, includeMessage: true).Main);
        Assert.Equal(es, OperationText.Remaining(time));
    }

}
