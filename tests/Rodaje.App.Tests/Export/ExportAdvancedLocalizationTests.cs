using Rodaje.App.Localization;
using Rodaje.App.Services.Inspector;
using Rodaje.App.Services.Settings;
using Rodaje.App.Tests.Support;
using Rodaje.App.Views.Export;
using Rodaje.Core.Editing;
using Rodaje.Core.Model;
using Rodaje.Core.Serialization;
using Rodaje.Core.Timing;
using Rodaje.Export;
using Rodaje.Export.Running;
using Rodaje.Media.Export;

namespace Rodaje.App.Tests.Export;

public class ExportAdvancedLocalizationTests
{
    [Theory]
    [InlineData("en", "29.97", "Same as sequence (29.97)", "Portrait 4:5", "MP3 (audio only)", "Embed selectable subtitle tracks in the video")]
    [InlineData("es", "29,97", "Como la secuencia (29,97)", "Retrato 4:5", "MP3 (solo audio)", "Incrustar pistas de subtítulos seleccionables en el video")]
    public void AdvancedLabelsKeepCanonicalValues(string language, string ntsc, string followRate, string portrait, string audioContainer, string subtitles)
    {
        using var folder = new TempDirectory();
        var ui = new UiText(language);
        Sequence sequence = ExportTestData.Project().Sequences[0];
        sequence.FrameRate = Rational.Ntsc30;
        var model = new ExportDialogModel(new ExportPreferences { Folder = folder.Path }, sequence, [], SimulatedEncoders.All,
            "Tấm bia bạc", null, default, null, ui);

        Assert.Equal(followRate, model.FrameRateLabels[0]);
        Assert.Equal(ntsc, model.FrameRateLabels[4]);
        Assert.Equal(Rational.Ntsc30, ExportGeometry.FrameRates[4].Rate);
        Assert.Equal(ExportGeometry.Sizes(sequence.Width, sequence.Height).Select(z => (z.Width, z.Height)),
            model.SizeChoices.Select(z => (z.Width, z.Height)));
        Assert.Contains(portrait, model.SizeChoices[7].Label, StringComparison.Ordinal);
        Assert.Equal(audioContainer, ExportAdvancedText.Container(ui, ExportContainer.Mp3));
        Assert.Equal(subtitles, ExportAdvancedText.Subtitle(ui, SubtitleExport.Embedded));

        foreach (RateChoice choice in Enum.GetValues<RateChoice>())
        {
            Assert.False(string.IsNullOrWhiteSpace(ExportAdvancedText.Rate(ui, choice)));
        }

        EncoderSpec original = Assert.IsType<EncoderSpec>(ExportEncoderCatalog.Find("h264_amf"));
        string encoderLabel = ExportAdvancedText.Encoder(ui, original);
        Assert.Contains("h264_amf", encoderLabel, StringComparison.Ordinal);
        Assert.Contains(language == "en" ? "Untested on AMD" : "Sin probar en un equipo AMD", encoderLabel, StringComparison.Ordinal);
        Assert.Contains("Nhãn gốc {0}", ExportAdvancedText.Encoder(ui, original with { Note = "Nhãn gốc {0}" }), StringComparison.Ordinal);
        Assert.Equal(1.5, TypedNumber.Parse("1.5"));
        Assert.Equal(1.5, TypedNumber.Parse("1,5"));
        Assert.Equal(1, TypedNumber.Parse("1.000"));
        Assert.Null(TypedNumber.Parse("1.000,5"));
        foreach (EncoderSpec builtIn in ExportEncoderCatalog.All.Where(e => e.Note is { Length: > 0 }))
        {
            Assert.Contains(ui.Raw("Export.Advanced.EncoderNote." + builtIn.Id), ExportAdvancedText.Encoder(ui, builtIn), StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("es")]
    public void EmbeddedSubtitlesUseTheClipClockButStandaloneSrtKeepsTheSequenceClock(string language)
    {
        using var folder = new TempDirectory();
        Project project = ExportTestData.Project();
        Sequence sequence = project.Sequences[0];
        sequence.VideoTracks[0].Clips[1].SourceOut = S(10);
        var visible = new Track { Id = "visible", Kind = TrackKind.Video, Name = "Phụ đề {0}", Role = TrackRoles.Subtitles };
        AddCue(visible, "outside", 5, 6, "Không xuất");
        AddCue(visible, "beginning", 7.8, 8.2, "Tấm bia bạc {0}");
        AddCue(visible, "middle", 9, 10, "Hà Nội");
        AddCue(visible, "ending", 11.8, 12.2, "Thăng Long");
        var hidden = new Track { Id = "hidden", Kind = TrackKind.Video, Name = "Hidden", Role = TrackRoles.Subtitles, Hidden = true };
        AddCue(hidden, "hidden-cue", 9, 10, "Not in the video");
        sequence.VideoTracks.Add(visible);
        sequence.VideoTracks.Add(hidden);

        var ui = new UiText(language);
        var model = new ExportDialogModel(new ExportPreferences { Folder = folder.Path }, sequence, [], SimulatedEncoders.All,
            "Tấm bia bạc", null, new SequenceMarks(S(8), S(12)), null, ui);
        Assert.True(model.AllowsSoftSubtitles);
        Assert.True(model.HasSubtitles);
        model.Update(s => s with { Subtitles = SubtitleExport.Embedded });
        ExportRequest request = model.CreatePreviewRequest(project, sequence.Id, folder.Path);
        ExportPlan plan = ExportPlan.Create(request, model.Encoders);
        Assert.Equal(SubtitleExport.Embedded, request.Settings.Subtitles);
        Assert.Equal((240L, 120L), (plan.FirstFrame, plan.FrameCount));
        ExportSubtitleTrack embedded = Assert.Single(plan.Metadata.Subtitles);
        Assert.Equal(visible.Name, embedded.Name);
        Assert.Equal(
            [new SubtitleCue(S(0), S(0.2), "Tấm bia bạc {0}"), new SubtitleCue(S(1), S(2), "Hà Nội"), new SubtitleCue(S(3.8), S(4), "Thăng Long")],
            embedded.Cues);
        Assert.False(visible.Hidden);
        Assert.True(plan.Request.Project.Sequences[0].VideoTracks[1].Hidden);

        IReadOnlyList<SubtitleCue> standalone = SubtitleEdits.CuesOf(visible);
        Assert.Equal(
            [new SubtitleCue(S(5), S(6), "Không xuất"), new SubtitleCue(S(7.8), S(8.2), "Tấm bia bạc {0}"),
                new SubtitleCue(S(9), S(10), "Hà Nội"), new SubtitleCue(S(11.8), S(12.2), "Thăng Long")],
            standalone);
        string path = folder.File("Phụ đề.srt");
        SubtitleFiles.Write(path, standalone);
        Assert.Equal(standalone, SubtitleFiles.Read(path).Cues);
    }

    private static Time S(double seconds) => Time.FromSeconds(seconds);

    private static void AddCue(Track track, string id, double start, double end, string text) =>
        track.Clips.Add(new Clip
        {
            Id = id, Start = S(start), SourceIn = Time.Zero, SourceOut = S(end) - S(start),
            Generator = new ClipGenerator { Text = text, Style = new TextStyle() },
        });
}
