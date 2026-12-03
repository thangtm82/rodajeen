using Rodaje.App.Localization;
using Rodaje.App.Services.Audio;
using Rodaje.App.Services.Inspector;
using Rodaje.Core.Effects;
using Rodaje.Core.Model;

namespace Rodaje.App.Tests.Inspector;

public sealed class ClipAudioLocalizationTests
{
    private readonly UiText _english = new("en");
    private readonly UiText _spanish = new("es");

    [Fact]
    public void PresetLabelsAndFadeCurvesAreProjectedFromTheirStableIds()
    {
        foreach (AudioPreset preset in AudioPresets.All)
        {
            Assert.Equal(_english.Raw($"AudioPreset.{preset.Id}.Name"), AudioPresetText.Name(preset, _english));
            Assert.Equal(preset.Name, AudioPresetText.Name(preset, _spanish));
            Assert.Equal(preset.Description, AudioPresetText.Help(preset, _spanish));
        }

        Assert.Equal("voz-redes", AudioPresets.All[0].Id);
        Assert.Equal("−3.5 dB · Social media voice", ClipAudioText.Summary(_english, -3.5, "dB", AudioPresets.All[0], true, false));
        Assert.Equal("−3,5 dB · Voz para redes", ClipAudioText.Summary(_spanish, -3.5, "dB", AudioPresets.All[0], true, false));
        Assert.Equal("0 dB · custom", ClipAudioText.Summary(_english, 0, "dB", null, true, false));
        Assert.Equal("0 dB · —", ClipAudioText.Summary(_spanish, 0, "dB", null, true, true));
        Assert.Equal("0 dB", ClipAudioText.Summary(_english, 0, "dB", null, false, false));

        Assert.Equal(EffectRegistry.FadeShapes.Length, EffectUi.FadeShapes.Count);
        foreach ((string id, string spanish) in EffectUi.FadeShapes)
        {
            Assert.Contains(id, EffectRegistry.FadeShapes);
            Assert.Equal(spanish, ClipAudioText.FadeShape(_spanish, id, spanish));
        }

        Assert.Equal("Constant power", ClipAudioText.FadeShape(_english, BuiltInEffects.FadeShapes.Power, "Potencia constante"));
        Assert.Equal("Curva de Ana", ClipAudioText.FadeShape(_english, "unknown", "Curva de Ana"));
    }

    [Fact]
    public void ClipRowsAndLoudnessTargetsKeepTheOriginalValues()
    {
        IReadOnlyList<ParameterSpec> rows = ParameterSpec.Audio(8);
        ParameterSpec gain = Assert.Single(rows, row => row.Name == BuiltInEffects.AudioParameters.GainDb);
        ParameterSpec fade = Assert.Single(rows, row => row.Name == BuiltInEffects.AudioParameters.FadeIn);
        Assert.Equal("Volume", InspectorParameterText.Label(_english, gain));
        Assert.Equal("Fundido de entrada", InspectorParameterText.Label(_spanish, fade));
        Assert.Equal(4, fade.Maximum);

        IReadOnlyList<(double Lufs, string Name)> targets = LoudnessNormalizer.Targets;
        Assert.Equal(new double[] { -14, -16, -23 }, targets.Select(target => target.Lufs));
        foreach ((double lufs, string spanish) in targets)
        {
            Assert.Equal(spanish, ClipAudioText.Target(_spanish, lufs, spanish));
        }

        Assert.Equal("−23 LUFS · broadcast (EBU R128)", ClipAudioText.Target(_english, targets[2].Lufs, targets[2].Name));
        Assert.Equal(-18.5, LoudnessNormalizer.ParseTarget("−18,5"));
        Assert.Equal(-18.5, LoudnessNormalizer.ParseTarget("-18.5 LUFS"));
        Assert.Null(LoudnessNormalizer.ParseTarget("-60.1"));
    }
}
