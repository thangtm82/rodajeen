using Rodaje.App.Localization;
using Rodaje.App.Services.Format;
using Rodaje.App.Services.Inspector;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;

namespace Rodaje.App.Tests.Inspector;

public class SequenceSummaryTests
{
    [Fact]
    public void SinSeleccion_MuestraFormatoYContenidoDeLaSecuencia()
    {
        var sequence = new Sequence { Id = "s", Name = "Principal", Width = 1080, Height = 1920, FrameRate = Rational.Fps30 };
        sequence.VideoTracks.Add(new Track { Id = "v1", Kind = TrackKind.Video });
        sequence.VideoTracks.Add(new Track { Id = "v2", Kind = TrackKind.Video });
        sequence.AudioTracks.Add(new Track { Id = "a1", Kind = TrackKind.Audio });
        sequence.VideoTracks[0].Clips.Add(new Clip { Id = "c", MediaId = "m", Start = Time.Zero, SourceIn = Time.Zero, SourceOut = Time.FromSeconds(12) });

        Dictionary<string, string> rows = SequenceSummary.Describe(sequence, new UiText("es")).ToDictionary(r => r.Label, r => r.Value);

        Assert.Equal("9:16", rows["Formato"]);
        Assert.Equal("1080×1920", rows["Resolución"]);
        Assert.Equal("30", rows["Cuadros por segundo"]);
        Assert.Equal("1", rows["Clips"]);
        Assert.Equal("2 de video y 1 de audio", rows["Pistas"]);
        Assert.Equal("0:12.000", rows["Duración"]);
    }

    [Theory]
    [InlineData("en", "29.97", "Frame rate", "Duration", "Tracks", "Video: 1 · Audio: 1", "Sequence “Thăng Long”")]
    [InlineData("es", "29,97", "Cuadros por segundo", "Duración", "Pistas", "1 de video y 1 de audio", "Secuencia «Thăng Long»")]
    public void FractionalRateIsSharedByInspectorAndViewerWithoutChangingTheSequence(
        string language, string rate, string rateLabel, string durationLabel, string trackLabel, string tracks, string title)
    {
        var text = new UiText(language);
        var sequence = new Sequence { Id = "s", Name = "Thăng Long", Width = 1080, Height = 1920, FrameRate = Rational.Ntsc30 };
        var video = new Track { Id = "v1", Kind = TrackKind.Video };
        sequence.VideoTracks.Add(video);
        sequence.AudioTracks.Add(new Track { Id = "a1", Kind = TrackKind.Audio });
        video.Clips.Add(new Clip { Id = "c", MediaId = "m", Start = Time.Zero, SourceIn = Time.Zero, SourceOut = Time.FromSeconds(12) });

        Dictionary<string, string> rows = SequenceSummary.Describe(sequence, text).ToDictionary(r => r.Label, r => r.Value);

        Assert.Equal(rate, ProjectFormatText.FramesPerSecond(text, sequence.FrameRate));
        Assert.Equal(rate, rows[rateLabel]);
        Assert.Equal("0:12.000", rows[durationLabel]);
        Assert.Equal(tracks, rows[trackLabel]);
        Assert.Equal($"9:16 · 1080×1920 · {rate} fps", ProjectFormatText.Describe(text, sequence));
        Assert.Equal(title, text.Format("Inspector.Sequence.Title", sequence.Name));
        Assert.Equal(new Rational(30_000, 1001), sequence.FrameRate);
        Assert.Equal("Thăng Long", sequence.Name);
        Assert.Equal("c", Assert.Single(video.Clips).Id);
    }

    [Theory]
    [InlineData("en", "23.976", "59.94", "2.38:1")]
    [InlineData("es", "23,976", "59,94", "2,38:1")]
    public void ProjectChoicesKeepRatiosAndEnumsDuringLocalization(string language, string film, string high, string custom)
    {
        var text = new UiText(language);
        Assert.Equal(film, ProjectFormatText.FramesPerSecond(text, Rational.Ntsc24));
        Assert.Equal(high, ProjectFormatText.FramesPerSecond(text, Rational.Ntsc60));
        Assert.Equal(custom, ProjectFormatText.Aspect(text, 2380, 1000));
        foreach (AspectChoice choice in ProjectFormats.Aspects)
        {
            Assert.False(string.IsNullOrWhiteSpace(ProjectFormatText.AspectUse(text, choice)));
        }

        foreach ((ClipFit fit, _, _) in ProjectFormats.FitChoices)
        {
            Assert.False(string.IsNullOrWhiteSpace(ProjectFormatText.FitLabel(text, fit)));
            Assert.False(string.IsNullOrWhiteSpace(ProjectFormatText.FitHelp(text, fit)));
        }

        foreach ((SequenceColorSpace space, _, _) in ProjectFormats.ColorSpaces)
        {
            Assert.False(string.IsNullOrWhiteSpace(ProjectFormatText.ColorHelp(text, space)));
        }
    }
}
