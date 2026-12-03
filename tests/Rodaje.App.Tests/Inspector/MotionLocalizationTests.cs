using Rodaje.App.Localization;
using Rodaje.App.Services.Inspector;
using Rodaje.Core.Effects;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;

namespace Rodaje.App.Tests.Inspector;

public sealed class MotionLocalizationTests
{
    private readonly UiText _english = new("en");
    private readonly UiText _spanish = new("es");

    [Fact]
    public void FactoryAnimationsUseTranslatedTileTextButKeepTheirPresetIds()
    {
        foreach (MotionPreset preset in MotionPresets.All)
        {
            Assert.Equal(preset.Name, MotionText.Name(_spanish, preset));
            Assert.Equal(preset.Description, MotionText.Help(_spanish, preset));
            Assert.Equal(_english.Raw($"Inspector.Motion.Preset.{preset.Id}.Name"), MotionText.Name(_english, preset));
            Assert.Equal(_english.Raw($"Inspector.Motion.Preset.{preset.Id}.Help"), MotionText.Help(_english, preset));
            Assert.NotEmpty(MotionPresets.Build(preset.Id, 1920, 1080, 5, MotionBase.Default));
        }

        MotionPreset slide = Assert.Single(MotionPresets.All, preset => preset.Id == MotionPresets.SlideIn);
        Assert.Equal("Slide in", MotionText.Name(_english, slide));
        var custom = new MotionPreset("custom", "Chuyển động của tôi", "Mô tả");
        Assert.Equal(custom.Name, MotionText.Name(_english, custom));
        Assert.Equal(custom.Description, MotionText.Help(_english, custom));
    }

    [Fact]
    public void GraphChoiceTextKeepsRepeatedEffectsAndSyntheticSpeedSeparate()
    {
        const string gain = BuiltInEffects.AudioParameters.GainDb;
        Time duration = Time.FromSeconds(8);
        var clip = new Clip
        {
            Id = "clip",
            Effects =
            [
                new() { Id = "first", Type = BuiltInEffects.Audio, Parameters = new() { [gain] = new() } },
                new() { Id = "second", Type = BuiltInEffects.Audio, Parameters = new() { [gain] = new() } },
            ],
            Duration = duration,
            Speed = new ClipSpeed { Curve = new SpeedCurve { Span = duration, Points = [new(0, 100), new(10_000, 200)] } },
        };
        ParameterSpec.Context context = new(1920, 1080, 8);
        IReadOnlyList<GraphParameter> en = GraphParameters.For(clip, context, _english);
        IReadOnlyList<GraphParameter> es = GraphParameters.For(clip, context, _spanish);

        Assert.Equal(GraphParameters.For(clip, context, UiText.Current), GraphParameters.For(clip, context));
        Assert.Equal(es.Select(item => (item.ClipId, item.EffectId, item.Spec)), en.Select(item => (item.ClipId, item.EffectId, item.Spec)));
        Assert.Equal("1. Volume and fades · Volume", en[0].Label);
        Assert.Equal("2. Volume and fades · Volume", en[1].Label);
        Assert.Equal(SpeedGraph.EffectId, en[2].EffectId);
        Assert.Equal("Clip speed", en[2].Label);
        Assert.Equal("1. Volumen y fundidos · Volumen", es[0].Label);
        Assert.Equal("2. Volumen y fundidos · Volumen", es[1].Label);
        Assert.Equal("Velocidad del clip", es[2].Label);
        Assert.Equal("“Volume” has no keyframes. Add them with the diamond in the inspector.", MotionText.EmptyGraph(_english, en[0].Spec));
        Assert.Equal("Elige un clip con parámetros animables.", MotionText.EmptyGraph(_spanish, null));
        Assert.Equal("−1.5", InspectorParameterText.Number(_english, -1.5));
        Assert.Equal("−1,5", InspectorParameterText.Number(_spanish, -1.5));
    }
}
