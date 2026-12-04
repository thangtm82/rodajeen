using Rodaje.App.Localization;
using Rodaje.App.Services.Settings;
using Rodaje.App.Tests.Support;
using Rodaje.App.Views.Export;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;
using Rodaje.Export;
using Rodaje.Media.Export;

namespace Rodaje.App.Tests.Export;

public sealed class ExportVersionsLocalizationTests
{
    [Theory]
    [InlineData("en", "Animated GIF", "built-in preset", "package preset", "custom preset", "selectable subtitles", "cropping the center", "was not found")]
    [InlineData("es", "GIF animado", "de serie", "de un paquete", "propio", "subtítulos seleccionables", "recortando al centro", "No se encontró")]
    public void VersionsLocalizeDisplayWithoutChangingNamesSettingsOrRange(string language, string gifLabel, string builtinOrigin,
        string packageOrigin, string userOrigin, string subtitleAdvice, string cropAdvice, string unknownPreset)
    {
        using var dir = new TempDirectory();
        var ui = new UiText(language);
        Project project = ExportTestData.Project();
        Sequence sequence = project.Sequences[0];
        var subtitles = new Track { Id = "s", Kind = TrackKind.Video, Role = TrackRoles.Subtitles };
        subtitles.Clips.Add(new Clip
        {
            Id = "title", Start = Time.FromSeconds(8), SourceOut = Time.FromSeconds(1),
            Generator = new ClipGenerator { Kind = GeneratorKinds.Text, Text = "Tấm bia bạc {0}" },
        });
        sequence.VideoTracks.Add(subtitles);
        var marks = new SequenceMarks(Time.FromSeconds(8), Time.FromSeconds(9));
        var preferences = new ExportPreferences { Folder = dir.Path };
        const string baseName = "Tấm bia bạc 1.5";
        string webName = baseName + " - Web 1080p";
        string[] existing = [dir.File(webName + ".mp4"), dir.File(webName + " (2).mp4")];
        File.WriteAllText(existing[0], "keep");
        var legacy = new ExportDialogModel(preferences, sequence, [], SimulatedEncoders.All, baseName, dir.Path, marks) { PendingOutputs = [existing[1]] };
        var localized = new ExportDialogModel(preferences, sequence, [], SimulatedEncoders.All, baseName, dir.Path, marks, null, ui)
        {
            PendingOutputs = [existing[1]],
        };
        foreach (ExportDialogModel model in new[] { legacy, localized })
        {
            model.SetOutputPath(dir.File(baseName + ".mp4"));
            model.SetPerformance(ExportPerformance.Fastest);
            model.Update(s => s with { Subtitles = SubtitleExport.Embedded });
        }

        string[] ids = [ExportPresets.YouTube1080p.Id, ExportPresets.Vertical.Id, ExportPresets.Gif.Id];
        IReadOnlyList<ExportRequest> requests = localized.CreateVersionRequests(ids, project, sequence.Id, dir.Path);
        Assert.Equal(legacy.CreateVersionRequests(ids, project, sequence.Id, dir.Path), requests);
        Assert.Equal(dir.File(webName + " (3).mp4"), requests[0].OutputPath);
        string verticalName = new(ExportPresets.Vertical.Name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
        Assert.Equal(dir.File(baseName + " - " + verticalName + ".mp4"), requests[1].OutputPath);
        Assert.Equal(dir.File(baseName + " - GIF animado.gif"), requests[2].OutputPath);
        Assert.Equal("keep", File.ReadAllText(existing[0]));
        Assert.All(requests, r => Assert.Equal(new ExportRange(Time.FromSeconds(8), Time.FromSeconds(9)), r.Range));
        Assert.All(requests, r => Assert.Equal(ExportPerformance.Fastest, r.Settings.Performance));
        Assert.Equal((1080, 1920, ExportFit.Crop), (requests[1].Settings.Video!.Width, requests[1].Settings.Video!.Height, requests[1].Settings.Video!.Fit));
        Assert.Equal(SubtitleExport.Embedded, requests[0].Settings.Subtitles);
        Assert.Equal(SubtitleExport.Burned, requests[2].Settings.Subtitles);
        Assert.Contains(gifLabel, localized.VersionsNote(ids)!, StringComparison.Ordinal);
        Assert.Contains(subtitleAdvice, localized.VersionsNote(ids)!, StringComparison.Ordinal);
        Assert.Null(localized.VersionsNote([ExportPresets.YouTube1080p.Id]));
        Assert.Equal(dir.Path, localized.VersionFolder);

        ExportPreset gif = ExportPresets.Gif;
        ExportPreset duplicate = gif with { Id = "package.same", Origin = ExportPresetOrigin.Package };
        ExportPreset package = duplicate with { Id = "package.other", Settings = gif.Settings with { SmartRender = false }, Description = "Paquete {0}" };
        var user = gif with { Id = "usuario.bia", Name = "Tấm bia bạc {7}", Origin = ExportPresetOrigin.User };
        var choices = ExportPresetLibrary.DistinctByName([gif, duplicate, package, user]);
        Assert.Equal([gif.Id, package.Id, user.Id], choices.Select(c => c.Preset.Id));
        Assert.Equal((gifLabel, builtinOrigin), (ExportVersionsText.Preset(ui, gif, true).Name, ExportVersionsText.Preset(ui, gif, true).Source));
        Assert.Equal((gif.Name, packageOrigin, package.Description), (ExportVersionsText.Preset(ui, package, true).Name,
            ExportVersionsText.Preset(ui, package, true).Source, ExportVersionsText.Preset(ui, package, true).Description));
        Assert.Equal((user.Name, userOrigin), (ExportVersionsText.Preset(ui, user, true).Name, ExportVersionsText.Preset(ui, user, true).Source));
        Assert.Contains(user.Name, ExportVersionsText.Preset(ui, user, true).AccessibleName, StringComparison.Ordinal);
        Assert.Null(ExportVersionsText.Preset(ui, user, false).Source);
        Assert.Contains(cropAdvice, ExportVersionsText.Preset(ui, ExportPresets.Vertical, false).Description, StringComparison.Ordinal);
        Assert.Contains("1 ", ExportVersionsText.Queued(ui, 1), StringComparison.Ordinal);
        Assert.Contains("3 ", ExportVersionsText.Queued(ui, 3), StringComparison.Ordinal);
        ArgumentException error = Assert.Throws<ArgumentException>(() => localized.CreateVersionRequests(["unknown {0}"], project, sequence.Id, dir.Path));
        Assert.Contains(unknownPreset, error.Message, StringComparison.Ordinal);
        Assert.Contains("unknown {0}", error.Message, StringComparison.Ordinal);
    }
}
