using Rodaje.App.Localization;
using Rodaje.App.Services.Audio;
using Rodaje.App.Views.Timeline;
using Rodaje.App.Views.Timeline.Logic;
using Rodaje.Core.Model;

namespace Rodaje.App.Tests.TimelineLogic;

public sealed class TrackHeaderLocalizationTests
{
    [Theory]
    [InlineData("en", "Main · magnetic · locked", "Main · free · locked", "Subtitles", "Volume +1.5 dB", "Volume −∞ dB", "Compact|Normal|Tall|Extra tall", "Request track from Hà Nội")]
    [InlineData("es", "Principal · magnética · bloqueada", "Principal · libre · bloqueada", "Subtítulos", "Volumen +1,5 dB", "Volumen −∞ dB", "Compacta|Normal|Alta|Muy alta", "Pedir la pista a Hà Nội")]
    public void TrackPresentationPreservesProjectValues(
        string locale, string magnetic, string free, string subtitle, string gain, string silence, string heights, string ownerRequest)
    {
        var text = new UiText(locale);
        var track = new Track { Id = "v1", Name = "Hà Nội", Locked = true };
        var main = new TrackRow(track, 0, 0, 40, IsMain: true);

        Assert.Equal(magnetic, TrackHeaderText.Caption(main, magnetic: true, text));
        Assert.Equal(free, TrackHeaderText.Caption(main, magnetic: false, text));
        Assert.Equal("Hà Nội", track.Name);
        Assert.Equal("v1", track.Id);
        Assert.True(track.Locked);
        var subtitles = new TrackRow(new Track { Kind = TrackKind.Video, Role = TrackRoles.Subtitles }, 1, 40, 40, IsMain: false);
        Assert.Equal(subtitle, TrackHeaderText.Caption(subtitles, magnetic: true, text));
        Assert.Equal(gain, TrackHeaderText.Gain(1.5, text));
        Assert.Equal(silence, TrackHeaderText.Gain(ClipDecorations.MinEnvelopeDb, text));
        Assert.Equal(new int?[] { 32, null, 96, 160 }, TrackHeaderText.Heights.Select(entry => entry.Height));
        Assert.Equal(heights.Split('|'), TrackHeaderText.Heights.Select(entry => text.Raw(entry.Key)));
        Assert.Equal(ownerRequest, text.Format("Timeline.Track.AskOwner", "Hà Nội"));
    }

    [Theory]
    [InlineData("en", "Social media voice", "No EQ or compressor", "Custom", "Record a voice-over on this track", "Record voice-over here…")]
    [InlineData("es", "Voz para redes", "Sin ecualizador ni compresor", "Personalizado", "Grabar voz en off en esta pista", "Grabar voz en off aquí…")]
    public void FactoryPresetProjectionPreservesMatchingAndVoiceOverCopy(
        string locale, string socialVoice, string noEffects, string custom, string recordHelp, string recordMenu)
    {
        var text = new UiText(locale);
        AudioPreset original = AudioPresets.SocialVoice;
        Assert.Equal("voz-redes", original.Id);
        List<EffectInstance> effects =
        [
            MakeEffect(BuiltInEffects.Equalizer, original.Equalizer!),
            MakeEffect(BuiltInEffects.Compressor, original.Compressor!),
        ];
        Assert.Same(original, AudioPresetCommands.Match(effects, out bool hasEffects));
        Assert.True(hasEffects);
        Assert.Equal(socialVoice, AudioPresetText.Name(original, text));
        foreach (AudioPreset preset in AudioPresets.All)
        {
            Assert.Equal(text.Raw($"AudioPreset.{preset.Id}.Name"), AudioPresetText.Name(preset, text));
            Assert.Equal(text.Raw($"AudioPreset.{preset.Id}.Help"), AudioPresetText.Help(preset, text));
        }

        effects[1].Parameters[BuiltInEffects.CompressorParameters.Threshold].Value = -24;
        Assert.Null(AudioPresetCommands.Match(effects, out hasEffects));
        Assert.True(hasEffects);
        Assert.Null(AudioPresetCommands.Match(Array.Empty<EffectInstance>(), out hasEffects));
        Assert.False(hasEffects);
        Assert.Equal(noEffects, text.Raw("Timeline.Track.NoAudioEffects"));
        Assert.Equal(custom, text.Raw("Timeline.Track.CustomAudioEffects"));
        Assert.Equal(recordHelp, text.Raw("Timeline.Track.RecordHelp"));
        Assert.Equal(recordMenu, text.Raw("Timeline.Track.Record"));
    }

    private static EffectInstance MakeEffect(string type, IReadOnlyDictionary<string, double> values)
    {
        var effect = new EffectInstance { Type = type };
        foreach ((string key, double value) in values)
        {
            effect.Parameters.Add(key, new Parameter { Value = value });
        }

        return effect;
    }
}
