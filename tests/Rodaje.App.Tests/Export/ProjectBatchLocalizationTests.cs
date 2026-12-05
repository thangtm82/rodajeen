using Rodaje.App.Localization;
using Rodaje.App.Tests.Support;
using Rodaje.App.Views.Export;
using Rodaje.Core.Model;
using Rodaje.Export;

namespace Rodaje.App.Tests.Export;

public sealed class ProjectBatchLocalizationTests
{
    [Theory]
    [InlineData("en", "invalid", "already open", "could not read", "no sequences", "entire first sequence", "Animated GIF", "project skipped")]
    [InlineData("es", "no es válida", "proyecto abierto", "no se pudo leer", "ninguna secuencia", "primera secuencia entera", "GIF animado", "omitió 1 proyecto")]
    public void TypedSkipsKeepRawDiagnosticsAndPlanningDoesNotDependOnLocale(string language, string invalid, string open,
        string broken, string empty, string wholeSequence, string gifName, string oneSkipped)
    {
        using var folder = new TempDirectory();
        var ui = new UiText(language);
        var a = ExportTestData.Project();
        a.Name = "Tấm bia bạc {4}";
        a.Sequences.Add(new Sequence { Id = "not-first", Name = "Không chọn" });
        var b = ExportTestData.Project();
        b.Name = a.Name;
        string first = folder.File("đầu tiên.rodaje");
        string second = folder.File("thứ hai.rodaje");
        string openPath = folder.File("đang mở.rodaje");
        string errorPath = folder.File("bị lỗi.rodaje");
        string emptyPath = folder.File("trống.rodaje");
        const string raw = "read error: Tấm bia bạc {0}";
        File.WriteAllText(folder.File(a.Name + ".mp4"), "keep");
        ExportSettings baseline = ExportPresets.YouTube1080p.Settings;
        ExportSettings settings = baseline with
        {
            Video = baseline.Video! with { Crop = new ExportCrop(0, 0, 1280, 720) },
            Performance = ExportPerformance.Fastest,
            Subtitles = SubtitleExport.Embedded,
        };
        ProjectBatchPlan plan = ProjectBatch.Plan(["", openPath, errorPath, first, emptyPath, first, second], settings,
            path => path == first ? a : path == second ? b : path == emptyPath ? new Project { Id = "empty" } : throw new IOException(raw),
            [folder.File(a.Name + " (2).mp4")], openPath);

        Assert.Equal(new[] { ProjectBatchSkipReason.InvalidPath, ProjectBatchSkipReason.OpenProject, ProjectBatchSkipReason.ReadFailed,
            ProjectBatchSkipReason.NoSequence }, plan.Skipped.Select(s => s.Reason));
        Assert.Equal(raw, plan.Skipped[2].Problem);
        Assert.Contains(invalid, ProjectBatchText.SkipLine(ui, plan.Skipped[0]), StringComparison.Ordinal);
        Assert.Contains(open, ProjectBatchText.SkipLine(ui, plan.Skipped[1]), StringComparison.Ordinal);
        Assert.Contains(empty, ProjectBatchText.SkipLine(ui, plan.Skipped[3]), StringComparison.Ordinal);
        string displayError = ProjectBatchText.SkipLine(ui, plan.Skipped[2]);
        Assert.Contains(broken, displayError, StringComparison.Ordinal);
        Assert.Contains("bị lỗi.rodaje", displayError, StringComparison.Ordinal);
        Assert.EndsWith(raw, displayError, StringComparison.Ordinal);

        Assert.Equal([a.Name + " (3).mp4", a.Name + " (4).mp4"], plan.OutputNames);
        Assert.Equal([a, b], plan.Requests.Select(r => r.Project));
        Assert.All(plan.Requests, r =>
        {
            Assert.Equal(folder.Path, r.ProjectDirectory);
            Assert.Equal("sec", r.SequenceId);
            Assert.Null(r.Range);
            Assert.Equal(settings with { Video = settings.Video! with { Crop = null } }, r.Settings);
        });
        Assert.Equal("keep", File.ReadAllText(folder.File(a.Name + ".mp4")));
        string label = ProjectBatchText.Preset(ui, ExportPresets.Gif);
        Assert.Equal(gifName, label);
        Assert.Contains(gifName, ProjectBatchText.Summary(ui, 2, label), StringComparison.Ordinal);
        Assert.Contains(wholeSequence, ProjectBatchText.Summary(ui, 2, label), StringComparison.Ordinal);
        Assert.Contains(oneSkipped, ProjectBatchText.Queued(ui, 2, 1), StringComparison.Ordinal);
    }
}
