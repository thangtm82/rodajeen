using System.Text.Json;
using System.Text.Json.Nodes;
using Rodaje.App.Localization;
using Rodaje.App.Tests.Support;
using Rodaje.App.Views.Export;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;
using Rodaje.Export;
using Rodaje.Export.Running;

namespace Rodaje.App.Tests.Export;

public sealed class ExportQueueRecoveryLocalizationTests
{
    private static string SettingsJson(ExportSettings settings) => JsonSerializer.Serialize(settings, ExportQueueJsonContext.Default.ExportSettings);

    [Theory]
    [InlineData("en", "2 exports", "beginning of its saved range", "could not be recovered", "next time it opens")]
    [InlineData("es", "2 exportaciones", "inicio de su rango guardado", "No se pudo recuperar", "la próxima vez que se abra")]
    public void RecoveryKeepsSnapshotsAndDistinguishesDamagedAndUnreadableQueue(string language, string twoJobs, string restart,
        string damaged, string unreadable)
    {
        using var folder = new TempDirectory();
        string queuePath = folder.File(ExportQueueStore.FileName);
        var store = new ExportQueueStore(queuePath);
        var ui = new UiText(language);
        Project original = ExportTestData.Project();
        original.Name = "Tấm bia bạc {0}";
        MediaSamples.Video(original.Media[0].Path, 10, 1920, 1080, Rational.Fps30, audio: true).ApplyTo(original.Media[0]);
        var range = new ExportRange(Time.FromSeconds(2), Time.FromSeconds(4));
        var first = new ExportRequest(original, "sec", folder.File("Tấm bia bạc {7}.mp4"),
            ExportPresets.Vertical.Settings with { Performance = ExportPerformance.Fastest, Subtitles = SubtitleExport.Embedded }, range)
        {
            ProjectDirectory = folder.Path,
        };
        var second = first with { OutputPath = folder.File("đợi lượt.mov"), Settings = ExportPresets.ProResMaster.Settings, Range = null };
        store.Save([(first, true), (second, false), (first with { OutputPath = folder.File("damaged.mp4") }, false)]);
        // An edited/open project is not what gets restored.
        original.Name = "Different project now open";
        var edited = JsonNode.Parse(File.ReadAllText(store.Path))!;
        edited["exports"]![2]!["projectJson"] = "{ rotten";
        File.WriteAllText(store.Path, edited.ToJsonString());
        byte[] saved = File.ReadAllBytes(store.Path);

        var pending = store.Load();
        Assert.Equal(ExportQueueLoadIssue.DamagedEntries, store.LoadIssue);
        Assert.Equal(1, store.Skipped);
        Assert.Equal(saved, File.ReadAllBytes(store.DamagedCopyPath));
        string warning = ExportQueueRecoveryText.Notice(ui, store)!;
        Assert.Contains(damaged, warning, StringComparison.Ordinal);
        Assert.Contains(store.DamagedCopyPath, warning, StringComparison.Ordinal);
        string dialog = ExportQueueRecoveryText.Summary(ui, pending);
        Assert.Contains(twoJobs, dialog, StringComparison.Ordinal);
        Assert.Contains(restart, dialog, StringComparison.Ordinal);
        Assert.Contains("Tấm bia bạc {7}.mp4", dialog, StringComparison.Ordinal);
        Assert.Contains("đợi lượt.mov", dialog, StringComparison.Ordinal);
        Assert.DoesNotContain(folder.Path, dialog, StringComparison.Ordinal);
        string capped = ExportQueueRecoveryText.Summary(ui, [.. pending, (first with { OutputPath = folder.File("third.mp4") }, false),
            (first with { OutputPath = folder.File("fourth.mp4") }, false)]);
        Assert.Contains("third.mp4", capped, StringComparison.Ordinal);
        Assert.Contains('…', capped);
        Assert.DoesNotContain("fourth.mp4", capped, StringComparison.Ordinal);

        ExportRequest[] resumed = [.. ExportQueueStore.ResumeRequests(pending)];
        Assert.Equal([first.OutputPath, second.OutputPath], resumed.Select(r => r.OutputPath));
        Assert.Equal("Tấm bia bạc {0}", resumed[0].Project.Name);
        Assert.NotSame(original, resumed[0].Project);
        Assert.Equal(SettingsJson(first.Settings), SettingsJson(resumed[0].Settings));
        Assert.Equal(SettingsJson(second.Settings), SettingsJson(resumed[1].Settings));
        Assert.Equal(range, resumed[0].Range);
        Assert.Null(resumed[1].Range);
        Assert.True(resumed[0].ContinueWithoutMissing);
        Assert.False(resumed[1].ContinueWithoutMissing);
        Assert.Equal(folder.Path, resumed[0].ProjectDirectory);
        ExportPlan plan = ExportPlan.Create(resumed[0], SimulatedEncoders.All);
        Assert.Equal(range.Start, plan.Start);
        Assert.Equal(range.End, plan.End);
        Assert.Equal(60L, plan.FrameCount);

        var busy = new ExportQueueStore(queuePath) { ReadBytes = _ => throw new IOException("busy"), Pause = _ => { } };
        Assert.Empty(busy.Load());
        Assert.Equal(ExportQueueLoadIssue.TemporarilyUnreadable, busy.LoadIssue);
        Assert.Null(busy.DamagedPath);
        Assert.Contains(unreadable, ExportQueueRecoveryText.Notice(ui, busy)!, StringComparison.Ordinal);
        Assert.Equal(saved, File.ReadAllBytes(queuePath));

        store.Clear();
        Assert.Empty(store.Load());
        Assert.Null(ExportQueueRecoveryText.Notice(ui, store));
        Assert.Equal(saved, File.ReadAllBytes(store.DamagedCopyPath));
    }
}
