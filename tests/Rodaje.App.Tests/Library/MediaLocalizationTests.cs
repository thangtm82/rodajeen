using Rodaje.App.Localization;
using Rodaje.App.Views.Library;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;

namespace Rodaje.App.Tests.Library;

public class MediaLocalizationTests
{
    [Theory]
    [InlineData("en", "Image", "29.97 fps", "44.1 kHz stereo", "6 channels", "Proxy 25%")]
    [InlineData("es", "Imagen", "29,97 fps", "44,1 kHz estéreo", "6 canales", "Proxy 25 %")]
    public void MetadataUsesSessionLocaleWithoutChangingTechnicalValues(
        string language, string imageLabel, string fps, string audio, string channels, string proxy)
    {
        var text = new UiText(language);
        var video = Video();
        var photo = new MediaRef { Path = "still.png", HasVideo = true, IsStillImage = true, Width = 800, Height = 600 };

        Assert.Equal(imageLabel, MediaDetails.DurationText(photo, null, text));
        Assert.Equal("—", MediaDetails.FrameRate(photo, text));
        Assert.Equal(fps, MediaDetails.FrameRate(video, text));
        Assert.Equal(audio, MediaDetails.Audio(video, text));
        Assert.Equal(channels, MediaDetails.AudioChannels(6, text));
        Assert.Equal($"00:00:04:00 · 1920×1080 · {fps} · {audio} · H.264 · AAC",
            MediaDetails.Summary(video, "00:00:04:00", MediaDetails.Codecs("h264", "aac", known: true), text));
        Assert.Equal(proxy, text.Format("Library.Media.Proxy.Progress", "25"));
        Assert.Equal(Rational.Ntsc30, video.FrameRate);
        Assert.Equal(44100, video.SampleRate);
    }

    [Theory]
    [InlineData("en", "Offline", "Duplicate: Cảnh {1}.mp4", "Tags: Đà Nẵng")]
    [InlineData("es", "Sin conexión", "Repetido: Cảnh {1}.mp4", "Etiquetas: Đà Nẵng")]
    public void TileCopiesUserNamesAndTagsVerbatim(string language, string offline, string duplicate, string tags)
    {
        var video = Video();
        var item = new MediaItem(video, isUsed: false, new UiText(language));
        item.SetMarks(0, MediaMark.None, ["Đà Nẵng"], offline: true, duplicateOf: "Cảnh {1}.mp4");

        Assert.Equal(offline, item.OfflineLabel);
        Assert.Equal(video.Name, item.Name);
        Assert.Equal(video.Path, item.Path);
        Assert.Equal("Đà Nẵng", item.TagsText);
        Assert.Contains(duplicate, item.Tooltip, StringComparison.Ordinal);
        Assert.Contains(tags, item.Tooltip, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("29,97 fps")]
    [InlineData("29.97 fps")]
    public void BothFpsSpellingsSelectTheSameMedia(string query)
    {
        var video = Video();
        var organization = new LibraryOrganization();
        var facts = new MediaFacts(video, organization);
        var numericRule = new SmartRule(SmartField.FrameRate, "29.97");
        var textRule = new SmartRule(SmartField.Text, query);
        var photo = new MediaFacts(new MediaRef { Path = "still.png", HasVideo = true, IsStillImage = true, FrameRate = Rational.Ntsc30 }, organization);

        Assert.True(LibraryFilter.Matches(facts, SearchText.Words(query)));
        Assert.False(LibraryFilter.Matches(photo, SearchText.Words(query)));
        Assert.True(SmartBin.Check(textRule, facts, organization, DateTimeOffset.UnixEpoch));
        Assert.True(SmartBin.Check(numericRule, facts, organization, DateTimeOffset.UnixEpoch));
        Assert.Equal("29.97", numericRule.Value);
        Assert.Equal(query, textRule.Value);
    }

    private static MediaRef Video() => new()
    {
        Id = "media-1", Name = "Cảnh {0}", Path = "Đà Nẵng.mp4",
        HasVideo = true, HasAudio = true, FrameRate = Rational.Ntsc30,
        Width = 1920, Height = 1080, SampleRate = 44100, AudioChannels = 2,
    };
}
