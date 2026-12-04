using Rodaje.App.Localization;
using Rodaje.App.Views.Export;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;
using Rodaje.Export;
using Rodaje.Export.Running;
using Rodaje.Media.Export;
using Rodaje.Media.Probe;

namespace Rodaje.App.Tests.Export;

public sealed class ExportStreamCopyLocalizationTests
{
    private const string FileName = "Tấm bia bạc {0}.mp4";

    [Theory]
    [InlineData("en", "Direct copy:", "Re-encoding:", "next: none", "more than one video layer", "output frame rate differs")]
    [InlineData("es", "Copia directa:", "Se recodifica:", "siguiente: ninguno", "más de una capa de video", "tasa de cuadros de la salida")]
    public void ActualPlannerPreservesCopyAndRawDiagnostics(string language, string copiedPrefix, string reencodedPrefix,
        string missingNext, string overlayReason, string rateReason)
    {
        var ui = new UiText(language);
        Project project = ExportTestData.Project();
        project.Media[0].Path = Path.Combine("medios", FileName);
        Sequence sequence = project.Sequences[0];
        sequence.FrameRate = Rational.Ntsc30;
        Track track = sequence.VideoTracks[0];
        track.Clips.RemoveAt(1);
        Clip clip = track.Clips[0];
        clip.SourceIn = Time.FromFrames(60, sequence.FrameRate);
        clip.SourceOut = Time.FromFrames(300, sequence.FrameRate);
        ExportSettings settings = new() { Video = new VideoExportSettings { Codec = ExportCodec.H264 } };
        var media = new FakeMedia(sequence);
        using var cancellation = new CancellationTokenSource();

        StreamCopyDecision Decide(ExportSettings use) => StreamCopyPlanner.Decide(
            ExportPlan.Create(new ExportRequest(project, sequence.Id, "x.mp4", use), SimulatedEncoders.All), media, cancellation.Token);

        StreamCopyDecision result = Decide(settings);
        ExportStreamCopy copy = Assert.IsType<ExportStreamCopy>(result.Copy);
        Assert.Equal(2, copy.StreamIndex);
        Assert.Equal(2.002001, copy.SeekSeconds, 6);
        Assert.Equal((60L, 240L, cancellation.Token), media.Inspected);
        Assert.Equal(FileName, Path.GetFileName(copy.SourcePath));
        Assert.StartsWith("Copia directa:", result.Explanation, StringComparison.Ordinal);
        Assert.Equal(StreamCopyReason.Copied, result.Display?.Reason);
        string displayed = ExportStreamCopyText.Describe(ui, result);
        Assert.StartsWith(copiedPrefix, displayed, StringComparison.Ordinal);
        Assert.Contains(FileName, displayed, StringComparison.Ordinal);
        Assert.Contains("H.264", displayed, StringComparison.Ordinal);
        Assert.Contains("1920×1080", displayed, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.GetDirectoryName(copy.SourcePath)!, displayed, StringComparison.Ordinal);

        const string raw = "packet: Tấm bia bạc {9}";
        clip.SourceIn = Time.FromFrames(61, sequence.FrameRate);
        media.Check = StreamCopyCheck.No(raw) with { Display = new(StreamCopyReason.StartNotKeyframe, [61L, 60L, null]) };
        result = Decide(settings);
        Assert.False(result.Copies);
        Assert.Equal("Se recodifica: " + raw + ".", result.Explanation);
        displayed = ExportStreamCopyText.Describe(ui, result);
        Assert.StartsWith(reencodedPrefix, displayed, StringComparison.Ordinal);
        Assert.Contains(missingNext, displayed, StringComparison.Ordinal);
        Assert.Contains("61", displayed, StringComparison.Ordinal);
        Assert.Contains("60", displayed, StringComparison.Ordinal);

        media.Check = StreamCopyCheck.No(raw);
        result = Decide(settings);
        Assert.Equal(result.Explanation, ExportStreamCopyText.Describe(ui, result));
        Assert.Equal(result.Explanation, ExportStreamCopyText.Describe(ui,
            result with { Display = new((StreamCopyReason)int.MaxValue, []) }));

        result = Decide(settings with { Video = settings.Video! with { FrameRate = Rational.Fps30 } });
        Assert.Equal(StreamCopyReason.OutputRate, result.Display?.Reason);
        Assert.Contains(rateReason, ExportStreamCopyText.Describe(ui, result), StringComparison.Ordinal);

        var overlay = new Track { Id = "overlay", Kind = TrackKind.Video, Name = "Título" };
        overlay.Clips.Add(new Clip { Id = "b", MediaId = "m", SourceIn = Time.Zero, SourceOut = Time.FromSeconds(1) });
        sequence.VideoTracks.Add(overlay);
        result = Decide(settings);
        Assert.Equal(StreamCopyReason.MultipleLayers, result.Display?.Reason);
        Assert.Contains(overlayReason, ExportStreamCopyText.Describe(ui, result), StringComparison.Ordinal);
        Assert.All(Enum.GetValues<StreamCopyReason>(), reason => Assert.False(string.IsNullOrWhiteSpace(ui.Raw("Export.StreamCopy." + reason))));
    }

    private sealed class FakeMedia(Sequence sequence) : IStreamCopyMedia
    {
        internal StreamCopyCheck Check { get; set; } = new(true, null, 2.002001, 2);

        internal (long First, long Count, CancellationToken Token) Inspected { get; private set; }

        public MediaInfo Probe(string path) => new()
        {
            Path = path,
            ContainerFormat = "mov,mp4",
            Duration = Time.FromFrames(480, sequence.FrameRate),
            ContainerStartTime = Time.Zero,
            Video = new VideoStreamInfo
            {
                StreamIndex = 2, Codec = "h264", PixelFormat = "yuv420p", BitDepth = 8,
                Width = sequence.Width, Height = sequence.Height, DisplayWidth = sequence.Width, DisplayHeight = sequence.Height,
                SampleAspectRatio = new Rational(1, 1), Rotation = 0, FrameRate = sequence.FrameRate, IsVariableFrameRate = false,
                FrameCount = 480, Duration = Time.FromFrames(480, sequence.FrameRate), StartTime = Time.Zero,
            },
        };

        public StreamCopyCheck Inspect(string path, long firstFrame, long frameCount, CancellationToken cancellationToken)
        {
            Inspected = (firstFrame, frameCount, cancellationToken);
            return Check;
        }
    }
}
