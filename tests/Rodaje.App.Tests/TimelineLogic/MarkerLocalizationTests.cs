using Rodaje.App.Localization;
using Rodaje.App.Views.Timeline.Logic;
using Rodaje.Core.Model;
using Rodaje.Core.Serialization;
using Rodaje.Core.Timing;
using Rodaje.Engine.Presentation;

namespace Rodaje.App.Tests.TimelineLogic;

public sealed class MarkerLocalizationTests
{
    [Theory]
    [InlineData("en", "(unnamed)", "2 markers · 1 region", "1 marker · 0 regions", "Double-click to go there")]
    [InlineData("es", "(sin nombre)", "2 marcadores · 1 región", "1 marcador · 0 regiones", "Doble clic para ir ahí")]
    public void RoundTripKeepsBlankLegacyAndUserNames(
        string locale, string placeholder, string summary, string singular, string goToHelp)
    {
        var text = new UiText(locale);
        const string chapter = "Hà Nội – mở đầu";
        const string note = "Giữ nguyên dấu và {ngoặc}.";
        var project = new Project
        {
            Id = "p",
            Name = "Hà Nội",
            Sequences =
            [
                new Sequence
                {
                    Id = "s",
                    Name = "Chương 1",
                    FrameRate = Rational.Fps30,
                    VideoTracks = [new Track { Id = "v1", Name = "V1", Kind = TrackKind.Video }],
                    Markers =
                    [
                        new Marker { Id = "blank", Time = Time.FromSeconds(2) },
                        new Marker { Id = "legacy", Time = Time.FromSeconds(5), Name = "Marcador 1" },
                    ],
                    Regions =
                    [
                        new Region { Id = "chapter", Start = Time.FromSeconds(8), End = Time.FromSeconds(12), Name = chapter, Note = note, Color = "#E5484D" },
                    ],
                },
            ],
        };
        string original = ProjectSerializer.Serialize(project);
        var reopened = ProjectSerializer.Deserialize(original);
        Sequence sequence = Assert.Single(reopened.Sequences);
        Marker empty = Assert.Single(sequence.Markers, marker => marker.Id == "blank");
        Marker legacy = Assert.Single(sequence.Markers, marker => marker.Id == "legacy");
        Region region = Assert.Single(sequence.Regions);

        Assert.Equal(placeholder, MarkerText.Name(empty.Name, text));
        Assert.Empty(empty.Name);
        Assert.Null(empty.Note);
        Assert.Null(empty.Color);
        Assert.Equal("Marcador 1", MarkerText.Name(legacy.Name, text));
        Assert.Equal(chapter, MarkerText.Name(region.Name, text));
        Assert.Equal("chapter", region.Id);
        Assert.Equal(note, region.Note);
        Assert.Equal("#E5484D", region.Color);
        Assert.Equal(Time.FromSeconds(8), region.Start);
        Assert.Equal(Time.FromSeconds(12), region.End);
        Assert.Equal("0:08.000", Timecode.Format(region.Start));
        Assert.Equal("0:12.000", Timecode.Format(region.End));
        Assert.Equal(summary, MarkerText.Summary(sequence.Markers.Count, sequence.Regions.Count, text));
        Assert.Equal(singular, MarkerText.Summary(1, 0, text));
        Assert.Equal(goToHelp, MarkerText.Tip(null, text));
        Assert.Equal(note + "\n\n" + goToHelp, MarkerText.Tip(region.Note, text));
        Assert.Equal(original, ProjectSerializer.Serialize(reopened));
    }
}
