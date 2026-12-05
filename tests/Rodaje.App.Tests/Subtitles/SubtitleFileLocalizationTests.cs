using System.Text;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Titles;
using Rodaje.App.Services.Shortcuts;
using Rodaje.App.Tests.Support;
using Rodaje.App.Views.Subtitles;
using Rodaje.Core.Commands;
using Rodaje.Core.Editing;
using Rodaje.Core.Model;
using Rodaje.Core.Serialization;
using Rodaje.Core.Timing;
using Rodaje.Export.Running;

namespace Rodaje.App.Tests.Subtitles;

public sealed class SubtitleFileLocalizationTests
{
    private static readonly Rational Rate = new(30000, 1001);

    [Theory]
    [InlineData("en", "Import subtitles", "Imported 3 subtitles", "Skipped 1 unreadable block.", "follow the full timeline")]
    [InlineData("es", "Importar subtítulos", "Se importaron 3 subtítulos", "Se omitió 1 bloque ilegible.", "siguen la línea de tiempo completa")]
    public void LocalizedFileWorkflowPreservesUnicodeAndSequenceTimes(
        string language, string commandText, string imported, string skipped, string clock)
    {
        var text = new UiText(language);
        var ui = new SubtitleFileText(text);
        using var folder = new TempDirectory();
        const string trackName = "Phụ đề {1}";
        string path = folder.File(trackName + ".vtt");
        File.WriteAllText(path,
            "WEBVTT\n\n00:07.600 --> 00:08.300\nTấm <00:08.000>bia bạc {0}\n\n"
            + "00:08.200 --> 00:10.000\nHà Nội &amp; Thăng Long\n\n"
            + "00:12.200 --> 00:13.000\nĐoạn sau\n\n"
            + "00:19.000 --> 00:18.000\ninvalid timing\n", new UTF8Encoding(false));
        SubtitleFileContent file = Assert.IsType<SubtitleFileContent>(SubtitleFiles.ReadWithinLimit(path));
        Assert.Equal(1, file.Skipped);
        Assert.Equal(new SubtitleCue(S(7.6), S(8.3), "Tấm bia bạc {0}"), file.Cues[0]);

        var sequence = new Sequence { Id = "s", Name = "Đoạn mở đầu", FrameRate = Rate, Width = 1080, Height = 1920 };
        var project = new Project { Id = "p", Name = "Tấm bia bạc", Sequences = [sequence] };
        string before = ProjectSerializer.Serialize(project);
        SequenceEditCommand command = Edits.ImportSubtitles(sequence.Id, file.Cues, SubtitleStyles.NewSubtitle(sequence), Path.GetFileNameWithoutExtension(path));
        Assert.Equal("Importar subtítulos", command.Description);
        Assert.Equal(commandText, HistoryText.CommandCaption(command).Display(text, command.Description));
        Assert.Equal(commandText, ui.Get("ImportTitle"));
        var importShortcut = ShortcutDisplay.Describe(SubtitleShortcuts.Catalog.Single(a => a.Id == SubtitleShortcuts.Import), text);
        var exportShortcut = ShortcutDisplay.Describe(SubtitleShortcuts.Catalog.Single(a => a.Id == SubtitleShortcuts.Export), text);
        Assert.Equal(commandText, importShortcut.Label);
        Assert.Equal(ui.Get("ExportTitle"), exportShortcut.Label);
        Assert.Contains(".vtt", importShortcut.Description, StringComparison.Ordinal);
        Assert.Contains(language == "en" ? "video export range" : "tramo de exportación del video", exportShortcut.Description, StringComparison.Ordinal);
        command.Apply(project);

        Track track = Assert.Single(sequence.VideoTracks);
        Assert.Equal(trackName, track.Name);
        Assert.Equal(TrackRoles.Subtitles, track.Role);
        IReadOnlyList<SubtitleCue> cues = SubtitleEdits.CuesOf(track);
        Assert.Equal(
            [new SubtitleCue(F(228), F(246), "Tấm bia bạc {0}"),
             new SubtitleCue(F(246), F(300), "Hà Nội & Thăng Long"),
             new SubtitleCue(F(366), F(390), "Đoạn sau")], cues);
        string success = ui.Imported(cues.Count, file.Skipped);
        Assert.StartsWith(imported, success);
        Assert.EndsWith(skipped, success);
        Assert.Equal("*.srt;*.vtt", ui.Both.Spec);

        foreach (SubtitleFormat format in Enum.GetValues<SubtitleFormat>())
        {
            string standalone = folder.File(SubtitleFiles.SuggestedFileName(project.Name, track.Name, format));
            SubtitleFiles.Write(standalone, cues);
            string report = ui.Exported(cues.Count, track.Name, standalone);
            Assert.Contains(Path.GetFileName(standalone), report, StringComparison.Ordinal);
            Assert.Contains(trackName, report, StringComparison.Ordinal);
            Assert.Contains(clock, report, StringComparison.Ordinal);
            byte[] bytes = File.ReadAllBytes(standalone);
            Assert.False(bytes.AsSpan().StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }));
            Assert.Contains(format == SubtitleFormat.Srt ? "00:00:07,608" : "00:00:07.608", Encoding.UTF8.GetString(bytes));
            Assert.Equal(cues.Select(c => c.Text), SubtitleFiles.Read(standalone).Cues.Select(c => c.Text));
        }

        // Embedded output uses the same cues, but clips and rebases them to the requested video segment.
        var embedded = Assert.Single(ExportPlan.SubtitleTracks(sequence, F(240), F(360)));
        Assert.Equal(
            [new SubtitleCue(Time.Zero, F(246) - F(240), "Tấm bia bạc {0}"),
             new SubtitleCue(F(246) - F(240), F(300) - F(240), "Hà Nội & Thăng Long")], embedded.Cues);
        command.Revert(project);
        Assert.Equal(before, ProjectSerializer.Serialize(project));
    }

    [Theory]
    [InlineData("en", "contains no readable subtitles", "exceeds the 32 MB limit", "Technical details:")]
    [InlineData("es", "no contiene subtítulos", "supera el límite de 32 MB", "Detalles técnicos:")]
    public void FileLimitAndMalformedContentAreDistinctAndIoDetailsArePreserved(
        string language, string emptyMessage, string limitMessage, string details)
    {
        var ui = new SubtitleFileText(new UiText(language));
        using var folder = new TempDirectory();
        string name = "Phụ đề {0}.srt";
        string path = folder.File(name);
        File.WriteAllText(path, "1\nbad data\n");
        SubtitleFileContent malformed = Assert.IsType<SubtitleFileContent>(SubtitleFiles.ReadWithinLimit(path));
        Assert.Empty(malformed.Cues);
        Assert.Equal(1, malformed.Skipped);
        string unreadable = ui.NoReadableCues(path, malformed.Skipped);
        Assert.Contains(name, unreadable, StringComparison.Ordinal);
        Assert.Contains(emptyMessage, unreadable, StringComparison.Ordinal);

        using (var stream = new FileStream(path, FileMode.Create))
        {
            stream.SetLength(SubtitleFiles.MaxFileBytes + 1);
        }

        Assert.Null(SubtitleFiles.ReadWithinLimit(path));
        Assert.Throws<InvalidDataException>(() => SubtitleFiles.Read(path));
        Assert.Contains(name, ui.TooLarge(path), StringComparison.Ordinal);
        Assert.Contains(limitMessage, ui.TooLarge(path), StringComparison.Ordinal);
        var error = new IOException("OS error 0x1234 at C:\\Phụ đề {0}.srt");
        foreach (bool importing in new[] { true, false })
        {
            string message = ui.Failure(importing, error);
            Assert.Contains(details, message, StringComparison.Ordinal);
            Assert.EndsWith(error.Message, message, StringComparison.Ordinal);
        }
    }

    private static Time F(long frames) => Time.FromFrames(frames, Rate);
    private static Time S(double seconds) => Time.FromSeconds(seconds);
}
