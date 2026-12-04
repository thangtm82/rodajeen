using Rodaje.App.Localization;
using Rodaje.App.Services.Audio;
using Rodaje.App.Services.Inspector;
using Rodaje.Audio.Processing;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;

namespace Rodaje.App.Tests.Inspector;

public class DynamicsLocalizationTests
{
    private readonly UiText _english = new("en");
    private readonly UiText _spanish = new("es");

    [Fact]
    public void TargetsAndSidechainKeepOriginalNamesAndSelectedKeys()
    {
        var clip = new Clip { Id = "c1", MediaId = "m1", SourceOut = Time.FromSeconds(3) };
        var track = new Track { Id = "a1", Kind = TrackKind.Audio, Name = "Lời kể {A}", Clips = [clip] };
        var sequence = new Sequence
        {
            Id = "s",
            AudioTracks = [track],
            AudioBuses = [new AudioBus { Id = "b1", Name = "Đà Nẵng" }],
        };
        var project = new Project
        {
            Id = "p",
            Sequences = [sequence],
            Media = [new MediaRef { Id = "m1", Name = "Thăng Long.wav", Path = "Thăng Long.wav", HasAudio = true }],
        };
        var owner = new DynamicsOwner(DynamicsOwnerKind.Bus, "b1");
        var en = DynamicsChoices.Targets(project, sequence, clip.Id, owner, _english);
        var es = DynamicsChoices.Targets(project, sequence, clip.Id, owner, _spanish);
        Assert.Equal<DynamicsOwner>(en.List.Values, es.List.Values);
        Assert.Equal(owner, en.Chosen);
        Assert.Equal(en.Chosen, es.Chosen);
        Assert.Equal("Clip “Thăng Long.wav”", en.List.Labels[0]);
        Assert.Equal("Track “Lời kể {A}”", en.List.Labels[1]);
        Assert.Equal("Pista «Lời kể {A}»", es.List.Labels[1]);
        Assert.Equal("Bus «Đà Nẵng»", es.List.Labels[2]);

        var sideEn = DynamicsChoices.Sidechains(sequence.AudioTracks, "departed-track", _english);
        var sideEs = DynamicsChoices.Sidechains(sequence.AudioTracks, "departed-track", _spanish);
        Assert.Equal<string?>(sideEn.List.Values, sideEs.List.Values);
        Assert.Null(sideEn.List.Values[0]);
        Assert.Equal("a1", sideEn.List.Values[1]);
        Assert.Equal("departed-track", sideEn.List.Values[sideEn.Selected]);
        Assert.Equal(sideEn.Selected, sideEs.Selected);
        Assert.Equal("Unavailable track", sideEn.List.Labels[sideEn.Selected]);
        Assert.Equal("Una pista que ya no está", sideEs.List.Labels[sideEs.Selected]);
    }

    [Fact]
    public void PresetProjectionKeepsSentinelsAndPayload()
    {
        AudioPreset voice = AudioPresets.SocialVoice;
        var en = DynamicsChoices.Presets(true, voice, _english);
        var es = DynamicsChoices.Presets(true, voice, _spanish);
        Assert.Equal<int>(en.List.Values, es.List.Values);
        Assert.Equal(en.Selected, es.Selected);
        Assert.Equal(-1, en.List.Values[0]);
        Assert.Equal(-2, en.List.Values[^1]);
        Assert.Same(voice, AudioPresets.All[en.List.Values[en.Selected]]);
        Assert.Equal("voz-redes", voice.Id);
        Assert.Equal(AudioPresetText.Name(voice, _english), en.List.Labels[en.Selected]);
        Assert.Equal("Voz para redes", es.List.Labels[es.Selected]);
        Assert.NotEqual(en.List.Labels[en.Selected], es.List.Labels[es.Selected]);
    }

    [Fact]
    public void CurveMetersAndParametersFollowTheLocaleWithoutChangingModelValues()
    {
        Assert.Equal("Threshold -18.5 dB · 2.5:1 · knee 3.5 dB", DynamicsText.Curve(_english, -18.5, 2.5, 3.5));
        Assert.Equal("Umbral -18,5 dB · ∞:1 · rodilla 3,5 dB",
            DynamicsText.Curve(_spanish, -18.5, CompressorSettings.InfiniteRatio, 3.5));
        Assert.Equal("−12.5", DynamicsText.Meter(_english, -12.5, false, -60));
        Assert.Equal("−2,5", DynamicsText.Meter(_spanish, 2.5, true, -60));
        Assert.Equal("−∞", DynamicsText.Meter(_spanish, -60, false, -60));

        foreach (ParameterSpec spec in ParameterSpec.ForEffect(BuiltInEffects.Compressor, default))
        {
            string key = "Inspector.Parameter." + spec.EffectType + "." + spec.Name;
            Assert.Equal(_english.Raw(key), InspectorParameterText.Label(_english, spec));
            Assert.Equal(_spanish.Raw(key), InspectorParameterText.Label(_spanish, spec));
        }

        ParameterSpec threshold = ParameterSpec.For(BuiltInEffects.Compressor, BuiltInEffects.CompressorParameters.Threshold, default);
        Assert.Equal(-18.5, threshold.ToModel(-18.5));
    }
}
