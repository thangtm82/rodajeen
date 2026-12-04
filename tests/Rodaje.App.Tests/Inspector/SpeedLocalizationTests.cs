using Rodaje.App.Localization;
using Rodaje.App.Services.Inspector;
using Rodaje.Core.Commands;
using Rodaje.Core.Editing;
using Rodaje.Core.Model;
using Rodaje.Core.Serialization;
using Rodaje.Core.Timing;
using Rodaje.Media.Proxies;

namespace Rodaje.App.Tests.Inspector;

public sealed class SpeedLocalizationTests
{
    [Theory]
    [InlineData("en", "1.5×", "1:05.3", "0.25×", "Frame blending", "Fast in", "43%")]
    [InlineData("es", "1,5×", "1:05,3", "0,25×", "Mezcla de cuadros", "Entrada rápida", "43 %")]
    public void LocalizedNumbersSamplingLabelsPresetNamesAndProxyFeedback(
        string locale, string rateLabel, string durationLabel, string threshold, string blend, string preset, string progress)
    {
        var text = new UiText(locale);
        Assert.Equal(rateLabel, SpeedText.Rate(text, new Rational(3, 2)));
        Assert.Equal(durationLabel, SpeedText.Duration(text, Time.FromSeconds(65.3)));
        Assert.Equal(new Rational(3, 2), SpeedMath.ParseRate(rateLabel));
        Assert.Equal(Time.FromSeconds(65.3), SpeedMath.ParseDuration(durationLabel));
        Assert.Contains(threshold, SpeedTabValues.AudioWarning(text, 0.125, hasAudio: true)!, StringComparison.Ordinal);
        Assert.Null(SpeedTabValues.AudioWarning(text, 0.125, hasAudio: false));
        Assert.Equal<FrameSampling>(SpeedTabValues.SamplingChoices().Values, SpeedTabValues.SamplingChoices(text).Values);
        Assert.Equal(blend, SpeedTabValues.SamplingChoices(text).Labels[1]);
        Assert.Equal(preset, SpeedText.Curve(text, SpeedPreset.FastIn, false));

        var clip = new Clip { Speed = new ClipSpeed { Reverse = true } };
        var media = new MediaRef { HasVideo = true, Width = 3840, Height = 2160 };
        var status = new ProxyStatus("Cảnh.mp4", ProxyState.Generating, 0.426);
        var policy = new ProxyPolicy();
        Assert.Contains(progress, ReverseProxyNotice.For(text, clip, media, status, policy)!.Text, StringComparison.Ordinal);
        Assert.Contains("Tệp {A}.mp4", ReverseProxyNotice.For(text, clip, media,
            status with { State = ProxyState.Failed, Message = "Tệp {A}.mp4" }, policy)!.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void DisplayingBothLocalesDoesNotChangeTheSavedCurve()
    {
        var project = ProjectFactory.CreateDefault("Đà Nẵng", new SequentialIdGenerator());
        Sequence sequence = project.Sequences[0];
        Time end = Time.FromSeconds(4);
        project.Media.Add(new MediaRef { Id = "m", Name = "Cảnh Việt.mp4", Duration = end, HasVideo = true });
        var clip = new Clip { Id = "v", MediaId = "m", SourceOut = end };
        sequence.VideoTracks[0].Clips.Add(clip);
        new UndoStack(project).Execute(Edits.ApplySpeedPreset(sequence.Id, clip.Id, SpeedPreset.FastIn));
        string before = ProjectSerializer.Serialize(project);

        foreach (string locale in new[] { "en", "es" })
        {
            var text = new UiText(locale);
            foreach (SpeedPreset preset in SpeedPresets.All)
            {
                Assert.Equal(text.Raw("Inspector.Speed.Preset." + preset), SpeedText.Curve(text, preset, false));
            }
        }

        Assert.Equal(before, ProjectSerializer.Serialize(project));
        Clip reopened = ProjectSerializer.Deserialize(before).Sequences[0].GetClip(clip.Id).Clip;
        Assert.Equal(SpeedPreset.FastIn, SpeedPresets.Match(reopened.Speed!.Curve!));
    }
}
