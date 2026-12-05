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

    [Theory]
    [InlineData("en", "29.97 fps", "Line 3: timecode", "is invalid at frame rate 30000/1001.")]
    [InlineData("es", "29,97 fps", "Línea 3: el código de tiempo", "no es válido a la tasa 30000/1001.")]
    public void EdlImportLocalizesInvalidDropFrameCodeWithoutChangingTheValidEdit(
        string language, string fps, string line, string rate)
    {
        const string edl = """
            TITLE: Thăng Long {0}
            FCM: DROP FRAME
            001 A001 V C 00:01:00;00 00:01:00;12 01:00:00;00 01:00:00;10
            002 A002 V C 00:01:00;02 00:01:00;12 01:00:00;00 01:00:00;10
            * FROM CLIP NAME: Tấm bia bạc {1}.mov
            """;
        var options = new InterchangeOptions { FrameRate = Rational.Fps25 };
        var report = new InterchangeReport();
        TimelineDraft draft = InterchangeFiles.ReadDraft(edl, InterchangeFormat.Edl, null, options, report);
        Clip clip = Assert.Single(draft.Sequence.VideoTracks[0].Clips);
        Assert.Equal(Rational.Ntsc30, draft.Sequence.FrameRate);
        Assert.Equal(Time.FromFrames(1800, Rational.Ntsc30), clip.SourceIn);
        Assert.Equal(Time.FromFrames(10, Rational.Ntsc30), clip.Duration);
        Assert.Equal("Tấm bia bạc {1}.mov", Assert.Single(draft.Project.Media).Name);
        InterchangeIssue issue = Assert.Single(report.Issues, i => i.Diagnostic?.Code == InterchangeDiagnosticCode.EdlInvalidEventTimecode);
        Assert.Equal(IssueSeverity.Lost, issue.Severity);
        Assert.Equal("A001", issue.Name);
        Assert.Equal("Línea 3: código de tiempo «00:01:00;00» que no vale a 30000/1001.", issue.Message);
        var text = new UiText(language);
        string projected = InterchangeUiText.Report(text, report, draft.Sequence, options);
        Assert.Contains(fps, projected, StringComparison.Ordinal);
        Assert.Contains(line, projected, StringComparison.Ordinal);
        Assert.Contains("00:01:00;00", projected, StringComparison.Ordinal);
        Assert.Contains(rate, projected, StringComparison.Ordinal);
        Assert.Contains(issue.Message, report.Summary()[0], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("en", "An EDL does not carry disabled clips.")]
    [InlineData("es", "Una EDL no incluye clips desactivados.")]
    public void EdlExportReportsOmittedClipWithItsOriginalNameAndSmptePosition(string language, string warning)
    {
        using var folder = new TempDirectory();
        Project project = ProjectWithTwoClips(folder);
        Sequence sequence = project.Sequences[0];
        sequence.StartTimecode = "01:00:00;00";
        sequence.VideoTracks[0].Clips[1].Enabled = false;
        var options = new InterchangeOptions { FrameRate = Rational.Ntsc30 };
        var report = new InterchangeReport();
        InterchangeOutput output = Assert.Single(InterchangeFiles.Serialize(project, sequence, folder.Path, InterchangeFormat.Edl, options, report));
        InterchangeIssue issue = Assert.Single(report.Issues, i => i.Diagnostic?.Code == InterchangeDiagnosticCode.EdlDisabledClipLost);
        Assert.Equal(("Tấm bia bạc B.mov", "clipB", IssueSeverity.Lost), (issue.Name, issue.ClipId, issue.Severity));
        Assert.Equal("La EDL no lleva clips desactivados.", issue.Message);
        Assert.Equal(Time.FromFrames(60, Rational.Ntsc30), issue.Time);
        string projected = InterchangeUiText.Report(new UiText(language), report, sequence, options);
        Assert.Contains("01:00:02;00  ", projected, StringComparison.Ordinal);
        Assert.Contains(issue.Name, projected, StringComparison.Ordinal);
        Assert.Contains(warning, projected, StringComparison.Ordinal);
        Assert.DoesNotContain(issue.Name, output.Text, StringComparison.Ordinal);
        TimelineDraft draft = InterchangeFiles.ReadDraft(output.Text, InterchangeFormat.Edl, folder.Path, options, new InterchangeReport());
        Assert.Equal(Time.FromFrames(60, Rational.Ntsc30), Assert.Single(draft.Sequence.VideoTracks[0].Clips).Duration);
    }

    [Theory]
    [InlineData("en", "was converted to a marker at its start", "has not been tested", "was skipped")]
    [InlineData("es", "se convirtió en un marcador en su inicio", "No se ha probado", "Se omitió")]
    public void FcpxmlReportsTranslateWarningsButPreserveAuthoredNamesAndEdit(
        string language, string regionWarning, string versionWarning, string skippedWarning)
    {
        using var folder = new TempDirectory();
        Project project = ProjectWithTwoClips(folder);
        Sequence sequence = project.Sequences[0];
        sequence.StartTimecode = "01:00:00;00";
        Time start = Time.FromFrames(15, Rational.Ntsc30);
        const string region = "Đoạn mở đầu {1}";
        sequence.Regions.Add(new Region
        {
            Id = "region", Name = region, Start = start, End = Time.FromFrames(30, Rational.Ntsc30),
        });
        var options = new InterchangeOptions { FrameRate = Rational.Ntsc30 };
        var exportReport = new InterchangeReport();
        string original = Assert.Single(InterchangeFiles.Serialize(
            project, sequence, folder.Path, InterchangeFormat.Fcpxml, options, exportReport)).Text;

        InterchangeIssue issue = Assert.Single(exportReport.Issues, i => i.Diagnostic?.Code == InterchangeDiagnosticCode.FcpxmlRegionBecomesMarker);
        Assert.Equal((IssueSeverity.Approximate, IssueKind.Marker, (Time?)start), (issue.Severity, issue.Kind, issue.Time));
        Assert.Equal($"Región «{region}» convertida en marcador al inicio.", issue.Message);
        var text = new UiText(language);
        string localized = InterchangeUiText.Report(text, exportReport, sequence, options);
        Assert.Contains("01:00:00;15  ", localized, StringComparison.Ordinal);
        Assert.Contains(region, localized, StringComparison.Ordinal);
        Assert.Contains(regionWarning, localized, StringComparison.Ordinal);
        Assert.Equal(region, Assert.Single(sequence.Regions).Name);
        Assert.Empty(sequence.Markers);

        // A future version and unknown element must not change the recognized edit.
        var external = System.Xml.Linq.XDocument.Parse(original);
        external.Root!.SetAttributeValue("version", "9.99");
        external.Descendants("spine").First().Add(new System.Xml.Linq.XElement("future-element"));
        var importReport = new InterchangeReport();
        TimelineDraft draft = InterchangeFiles.ReadDraft(
            external.ToString(), InterchangeFormat.Fcpxml, folder.Path, options, importReport);
        Assert.Equal("01:00:00;00", draft.Sequence.StartTimecode);
        Assert.Equal(Rational.Ntsc30, draft.Sequence.FrameRate);
        Assert.Empty(draft.Sequence.Regions);
        Marker marker = Assert.Single(draft.Sequence.Markers);
        Assert.Equal((region, start), (marker.Name, marker.Time));
        List<Clip> clips = draft.Sequence.VideoTracks[0].Clips;
        Assert.Equal(2, clips.Count);
        Assert.Equal(Time.FromFrames(60, Rational.Ntsc30), clips[1].Start);
        Assert.Equal(Time.FromFrames(60, Rational.Ntsc30), clips[1].Duration);
        Assert.Contains(draft.Project.Media, m => m.Name == "Tấm bia bạc B.mov");
        Assert.Contains(importReport.Issues, i => i.Diagnostic?.Code == InterchangeDiagnosticCode.FcpxmlSpineItemSkipped);
        Assert.Contains(importReport.Issues, i => i.Diagnostic?.Code == InterchangeDiagnosticCode.FcpxmlUntestedVersion);
        string imported = InterchangeUiText.Report(text, importReport, draft.Sequence, options);
        Assert.Contains(versionWarning, imported, StringComparison.Ordinal);
        Assert.Contains("9.99", imported, StringComparison.Ordinal);
        Assert.Contains(skippedWarning, imported, StringComparison.Ordinal);
        Assert.Contains("future-element", imported, StringComparison.Ordinal);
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
