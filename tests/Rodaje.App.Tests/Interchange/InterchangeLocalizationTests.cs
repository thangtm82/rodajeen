using Rodaje.App.Localization;
using Rodaje.App.Services.Interchange;
using Rodaje.App.Services.Shortcuts;
using Rodaje.App.Tests.Support;
using Rodaje.Core.Interchange;
using Rodaje.Core.Model;
using Rodaje.Core.Serialization;
using Rodaje.Core.Timing;

namespace Rodaje.App.Tests.Interchange;

public sealed class InterchangeLocalizationTests
{
    private static readonly Rational Rate = new(30000, 1001);

    [Fact]
    public void ReportsKeepSeverityOrderAndRawDiagnosticsWithLocaleSpecificLabels()
    {
        var english = new UiText("en");
        var spanish = new UiText("es");
        const string name = "Tấm bia bạc {2}";
        const string raw = "Diagnóstico original {args} / 1.25";
        var report = new InterchangeReport();
        var sequence = new Sequence { Name = name, FrameRate = Rate, StartTimecode = "01:00:00;00" };
        var options = new InterchangeOptions();
        Time later = Time.FromFrames(30, Rate);
        report.Add(IssueSeverity.Info, IssueKind.Media, raw);
        report.Add(IssueSeverity.Lost, IssueKind.Color, raw, name, "a", later);
        report.Add(IssueSeverity.Lost, IssueKind.Color, raw, name, "b", Time.Zero);
        report.Add(IssueSeverity.Approximate, IssueKind.Media, raw, name, "c", Time.Zero);

        Assert.Equal(["Lost (2): " + raw, "Approximate: " + raw, "Info: " + raw], InterchangeUiText.Summary(english, report));
        Assert.Equal(["Perdido (2): " + raw, "Aproximado: " + raw, "Info: " + raw], InterchangeUiText.Summary(spanish, report));
        string[] lines = InterchangeUiText.Report(english, report, sequence, options).Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("Info: " + raw, lines[0]);
        Assert.Equal($"01:00:00;00  Lost: “{name}” {raw}", lines[1]);
        Assert.Equal($"01:00:00;00  Approximate: “{name}” {raw}", lines[2]);
        Assert.Equal($"01:00:01;00  Lost: “{name}” {raw}", lines[3]);
        Assert.Equal(InterchangeService.ReportText(report, sequence, options), InterchangeUiText.Report(spanish, report, sequence, options));
        Assert.Empty(InterchangeUiText.Report(english, new InterchangeReport(), sequence, options));

        // Fallback when the authored sequence start cannot be parsed as SMPTE.
        sequence.StartTimecode = "invalid";
        Assert.Contains("1.00 s  Lost:", InterchangeUiText.Report(english, report, sequence, options), StringComparison.Ordinal);
        Assert.Contains("1,00 s  Perdido:", InterchangeUiText.Report(spanish, report, sequence, options), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("en", "Import timeline", "Export timeline", "1 clip", "1 issue", "No compound clip was placed.")]
    [InlineData("es", "Importar línea de tiempo", "Exportar línea de tiempo", "1 clip", "1 aviso", "No se colocó un clip compuesto.")]
    public void ShortcutLabelsAndImportNoticeUseSessionLocale(string language, string import, string export, string oneClip, string oneIssue, string sequenceOnly)
    {
        var text = new UiText(language);
        Assert.Equal(import, ShortcutDisplay.Describe(InterchangeShortcuts.Catalog[0], text).Label);
        Assert.Equal(export, ShortcutDisplay.Describe(InterchangeShortcuts.Catalog[1], text).Label);
        Assert.Contains("FCPXML", ShortcutDisplay.Describe(InterchangeShortcuts.Catalog[1], text).Description, StringComparison.Ordinal);
        Assert.Equal("file.importTimeline", InterchangeShortcuts.Catalog[0].Id);
        Assert.Empty(InterchangeShortcuts.Catalog[0].DefaultKeys(ShortcutPreset.Rodaje));
        const string name = "Thăng Long {0}";
        string notice = InterchangeUiText.ImportResult(text, name, 1, 1, placedCompound: true);
        Assert.Contains(name, notice, StringComparison.Ordinal);
        Assert.Contains(oneClip, notice, StringComparison.Ordinal);
        Assert.Contains(oneIssue, notice, StringComparison.Ordinal);
        Assert.Contains(sequenceOnly, InterchangeUiText.ImportResult(text, name, 0, 0, placedCompound: false), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(InterchangeFormat.Edl)]
    [InlineData(InterchangeFormat.Fcpxml)]
    [InlineData(InterchangeFormat.Otio)]
    public async Task ReportsDoNotChangeWrittenFilesAtFractionalRate(InterchangeFormat format)
    {
        using var folder = new TempDirectory();
        Project project = TwoTracks(folder);
        Sequence sequence = project.Sequences[0];
        string original = ProjectSerializer.Serialize(project);
        InterchangeOptions options = InterchangeService.OptionsFor(sequence);
        InterchangeReport preview = InterchangeService.Preview(project, sequence.Id, format, options);
        _ = InterchangeUiText.Summary(new UiText("en"), preview);
        string path = folder.File("Thăng Long {0}" + InterchangeFiles.Extension(format));
        (IReadOnlyList<string> files, InterchangeReport report) = await InterchangeService.ExportAsync(path, project, sequence.Id, options);
        byte[][] english = await Task.WhenAll(files.Select(f => File.ReadAllBytesAsync(f)));
        _ = InterchangeUiText.Report(new UiText("en"), report, sequence, options);
        _ = InterchangeUiText.Summary(new UiText("es"), preview);
        (IReadOnlyList<string> repeated, InterchangeReport repeatedReport) = await InterchangeService.ExportAsync(path, project, sequence.Id, options);
        _ = InterchangeUiText.Report(new UiText("es"), repeatedReport, sequence, options);
        Assert.Equal(files, repeated);
        Assert.Equal(report.Issues, repeatedReport.Issues);
        Assert.Equal(original, ProjectSerializer.Serialize(project));

        int count = format == InterchangeFormat.Edl ? 2 : 1;
        Assert.Equal(count, files.Count);
        for (int i = 0; i < count; i++)
        {
            Assert.Equal(english[i], await File.ReadAllBytesAsync(files[i]));
            InterchangeOptions expectedOptions = format == InterchangeFormat.Edl
                ? new InterchangeOptions { FrameRate = Rate, VideoTracks = [i], IncludeAudio = i == 0 }
                : options;
            TimelineDraft expected = Fidelity.Project(project, sequence, format, expectedOptions, new InterchangeReport());
            TimelineDraft actual = InterchangeFiles.ReadDraft(await File.ReadAllTextAsync(files[i]), format, folder.Path, expectedOptions, new InterchangeReport());
            Assert.Null(Fidelity.Difference(expected, actual));
        }

        var selected = new InterchangeOptions { FrameRate = Rate, VideoTracks = [1] };
        IReadOnlyList<InterchangeOutput> selectedOutputs = InterchangeFiles.Serialize(project, sequence, folder.Path, format, selected, new InterchangeReport());
        TimelineDraft selectedDraft = InterchangeFiles.ReadDraft(Assert.Single(selectedOutputs).Text, format, folder.Path, selected, new InterchangeReport());
        Assert.DoesNotContain(selectedDraft.Sequence.AllTracks.SelectMany(t => t.Clips), clip =>
            selectedDraft.Project.Media.Any(m => m.Id == clip.MediaId && m.Path.EndsWith("Tấm bia bạc A.mov", StringComparison.Ordinal)));
        Assert.Contains(selectedDraft.Sequence.AllTracks.SelectMany(t => t.Clips), clip =>
            selectedDraft.Project.Media.Any(m => m.Id == clip.MediaId && m.Path.EndsWith("Tấm bia bạc B.mov", StringComparison.Ordinal)));
    }

    private static Project TwoTracks(TempDirectory folder)
    {
        var sequence = new Sequence { Id = "seq", Name = "Thăng Long {0}", FrameRate = Rate, StartTimecode = "01:00:00;00" };
        var project = new Project { Id = "project", Name = "Hà Nội", Sequences = [sequence] };
        for (int i = 0; i < 2; i++)
        {
            string tag = i == 0 ? "A" : "B";
            string file = folder.File("Tấm bia bạc " + tag + ".mov");
            var media = new MediaRef { Id = "media-" + tag, Name = Path.GetFileName(file), Path = file, Reel = "REEL" + tag, FrameRate = Rate };
            MediaSamples.Video(file, 10, 1920, 1080, Rate, audio: true).ApplyTo(media);
            project.Media.Add(media);
            sequence.VideoTracks.Add(new Track
            {
                Id = "video-" + tag, Name = "Video " + tag, Kind = TrackKind.Video,
                Clips = [new Clip
                {
                    Id = "clip-" + tag, MediaId = media.Id, Start = Time.FromFrames(240 + 60 * i, Rate),
                    SourceIn = Time.FromFrames(15, Rate), SourceOut = Time.FromFrames(75, Rate),
                }],
            });
        }

        return project;
    }
}
