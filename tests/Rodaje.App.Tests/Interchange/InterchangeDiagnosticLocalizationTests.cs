using System.Text.Json.Nodes;
using Rodaje.App.Localization;
using Rodaje.App.Services.Interchange;
using Rodaje.App.Tests.Support;
using Rodaje.Core.Interchange;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;

namespace Rodaje.App.Tests.Interchange;

public sealed class InterchangeDiagnosticLocalizationTests
{
    [Theory]
    [InlineData("en", "Unknown media reference", "Approximate (2):", "Lost:")]
    [InlineData("es", "Referencia de medio desconocida", "Aproximado (2):", "Perdido:")]
    public void TypedMessagesAndRawFallbackKeepArgumentsAndGrouping(string language, string reference, string count, string lost)
    {
        var text = new UiText(language);
        var report = new InterchangeReport();
        const string value = "Filmbox{1}.1 ở Hà Nội";
        const string raw = "Referencia heredada {a}: 29.97";
        var diagnostic = new InterchangeDiagnostic(InterchangeDiagnosticCode.OtioUnknownMediaReference, value);
        report.Add(IssueSeverity.Approximate, IssueKind.Unknown, raw, "Tên", diagnostic: diagnostic);
        report.Add(IssueSeverity.Approximate, IssueKind.Unknown, raw, "Khác", diagnostic: diagnostic);
        report.Add(IssueSeverity.Lost, IssueKind.Media, "raw {unknown}", diagnostic: new((InterchangeDiagnosticCode)int.MaxValue, "ignored"));

        IReadOnlyList<string> summary = InterchangeUiText.Summary(text, report);
        Assert.Equal(lost + " raw {unknown}", summary[0]);
        Assert.StartsWith(count + " " + reference, summary[1], StringComparison.Ordinal);
        Assert.Contains(value, summary[1], StringComparison.Ordinal);
        Assert.Equal(raw, report.Issues[0].Message);
        Assert.Equal(raw, report.Issues[1].Message);
        Assert.Contains(raw, report.Summary()[1], StringComparison.Ordinal);
        string lines = InterchangeUiText.Report(text, report, new Sequence(), new InterchangeOptions());
        Assert.Contains("Tên", lines, StringComparison.Ordinal);
        Assert.Contains("Khác", lines, StringComparison.Ordinal);
        Assert.Contains(value, lines, StringComparison.Ordinal);

        foreach (InterchangeDiagnosticCode code in Enum.GetValues<InterchangeDiagnosticCode>().Where(code => code != InterchangeDiagnosticCode.Unknown))
        {
            Assert.False(string.IsNullOrWhiteSpace(text.Raw("Interchange.Diagnostic." + code)));
        }
    }

    [Theory]
    [InlineData("en", "changed outside Rodaje")]
    [InlineData("es", "se modificó fuera de Rodaje")]
    public void OtioExternalTrimProducesTypedWarningAndPreservesUnaffectedPrivateState(string language, string warning)
    {
        using var folder = new TempDirectory();
        var options = new InterchangeOptions { FrameRate = Rational.Ntsc30 };
        Project project = ProjectWithTwoClips(folder);
        Sequence sequence = project.Sequences[0];
        var report = new InterchangeReport();
        string original = Assert.Single(InterchangeFiles.Serialize(project, sequence, folder.Path, InterchangeFormat.Otio, options, report)).Text;
        TimelineDraft intact = InterchangeFiles.ReadDraft(original, InterchangeFormat.Otio, folder.Path, options, new InterchangeReport());
        Assert.Equal("ghi chú riêng A", intact.Sequence.VideoTracks[0].Clips[0].Note);
        Assert.Equal("ghi chú riêng B", intact.Sequence.VideoTracks[0].Clips[1].Note);

        JsonNode edited = JsonNode.Parse(original)!;
        JsonNode first = edited["tracks"]!["children"]![0]!["children"]!.AsArray()
            .OfType<JsonNode>().First(n => n["OTIO_SCHEMA"]!.GetValue<string>().StartsWith("Clip.", StringComparison.Ordinal));
        first["source_range"]!["duration"]!["value"] = 40;
        var editReport = new InterchangeReport();
        TimelineDraft imported = InterchangeFiles.ReadDraft(edited.ToJsonString(), InterchangeFormat.Otio, folder.Path, options, editReport);
        List<Clip> clips = imported.Sequence.VideoTracks[0].Clips;
        Assert.Equal(2, clips.Count);
        Assert.Equal(Time.FromFrames(40, Rational.Ntsc30), clips[0].Duration);
        Assert.NotEqual("ghi chú riêng A", clips[0].Note);
        Assert.Equal("ghi chú riêng B", clips[1].Note);

        InterchangeIssue issue = Assert.Single(editReport.Issues, i => i.Diagnostic?.Code == InterchangeDiagnosticCode.OtioClipEditedOutside);
        Assert.Equal(IssueSeverity.Info, issue.Severity);
        Assert.Equal("Tấm bia bạc A.mov", issue.Name);
        Assert.Equal("Rodaje descartó sus ajustes porque el clip cambió fuera.", issue.Message);
        Assert.Contains(warning, InterchangeUiText.Report(new UiText(language), editReport, imported.Sequence, options), StringComparison.Ordinal);
    }

    private static Project ProjectWithTwoClips(TempDirectory folder)
    {
        var track = new Track { Id = "v1", Name = "V1", Kind = TrackKind.Video };
        var sequence = new Sequence { Id = "seq", Name = "Thăng Long {0}", FrameRate = Rational.Ntsc30, VideoTracks = [track] };
        var project = new Project { Id = "p", Sequences = [sequence] };
        for (int i = 0; i < 2; i++)
        {
            string label = i == 0 ? "A" : "B";
            string name = "Tấm bia bạc " + label + ".mov";
            var media = new MediaRef { Id = "m" + label, Name = name, Path = folder.File(name) };
            MediaSamples.Video(media.Path, 10, 1920, 1080, Rational.Ntsc30, audio: true).ApplyTo(media);
            project.Media.Add(media);
            track.Clips.Add(new Clip
            {
                Id = "clip" + label, MediaId = media.Id, Note = "ghi chú riêng " + label,
                Start = Time.FromFrames(60 * i, Rational.Ntsc30),
                SourceIn = Time.Zero, SourceOut = Time.FromFrames(60, Rational.Ntsc30),
            });
        }

        return project;
    }
}
