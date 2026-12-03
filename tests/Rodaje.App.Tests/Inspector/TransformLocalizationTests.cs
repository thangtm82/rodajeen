using Rodaje.App.Localization;
using Rodaje.App.Services.Inspector;
using Rodaje.Core.Effects;
using Rodaje.Core.Model;

namespace Rodaje.App.Tests.Inspector;

public sealed class TransformLocalizationTests
{
    private readonly UiText _english = new("en");
    private readonly UiText _spanish = new("es");

    [Fact]
    public void TransformLabelsAndFormattingAreProjectionsOfUnchangedSpecifications()
    {
        IReadOnlyList<ParameterSpec> specs = ParameterSpec.Transform(1920, 1080);
        foreach (ParameterSpec spec in specs)
        {
            Assert.Equal(BuiltInEffects.Transform, spec.EffectType);
            Assert.Equal(spec.Label, InspectorParameterText.Label(_spanish, spec));
            Assert.Equal(_english.Raw($"Inspector.Parameter.{spec.EffectType}.{spec.Name}"), InspectorParameterText.Label(_english, spec));
        }

        ParameterSpec rotation = Assert.Single(specs.Where(spec => spec.Name == BuiltInEffects.TransformParameters.Rotation));
        Assert.Equal("Rotation", InspectorParameterText.Label(_english, rotation));
        Assert.Equal("Rotación", InspectorParameterText.Label(_spanish, rotation));
        Assert.Equal("−0.5", InspectorParameterText.Number(_english, -0.5));
        Assert.Equal("−0,5", InspectorParameterText.Number(_spanish, -0.5));
        Assert.Equal(0.5, rotation.ToModel(TypedNumber.Parse("0.5") ?? double.NaN));
        Assert.Equal(0.5, rotation.ToModel(TypedNumber.Parse("0,5") ?? double.NaN));
        Assert.Equal("0.5", TypedNumber.Format(rotation.ToBox(0.5), rotation.Decimals, _english.NumberFormat));
        Assert.Equal("0,5", TypedNumber.Format(rotation.ToBox(0.5), rotation.Decimals, _spanish.NumberFormat));
        Assert.Equal(-360, rotation.Minimum);
        Assert.Equal(360, rotation.Maximum);
    }

    [Fact]
    public void BlendAndInterpolationKeepTheirOriginalKeysAndOrdering()
    {
        for (int index = 0; index < EffectUi.BlendModes.Count; index++)
        {
            (string mode, string spanish) = EffectUi.BlendModes[index];
            Assert.Equal(mode, EffectRegistry.BlendModes[index]);
            Assert.Equal(spanish, InspectorParameterText.Blend(_spanish, mode));
            Assert.Equal(_english.Raw("Inspector.Transform.Blend." + mode), InspectorParameterText.Blend(_english, mode));
        }

        for (int index = 0; index < KeyframeEase.Options.Count; index++)
        {
            (string spanish, Interpolation value) = KeyframeEase.Options[index];
            Assert.Equal(index, KeyframeEase.IndexOf(value));
            Assert.Equal(spanish, InspectorParameterText.EaseLabel(_spanish, value, spanish));
            Assert.Equal(KeyframeEase.Help(value), InspectorParameterText.EaseHelp(_spanish, value));
            Assert.Equal(_english.Raw("Inspector.Parameter.Ease." + value), InspectorParameterText.EaseLabel(_english, value, spanish));
        }

        Assert.Equal("3 keyframes", InspectorParameterText.Count(_english, 3));
        Assert.Equal("1 keyframe", InspectorParameterText.Count(_spanish, 1));
    }

    [Fact]
    public void UnknownEffectLabelIsNotTranslatedByMatchingAnotherEffectsParameter()
    {
        ParameterSpec rotation = ParameterSpec.For(BuiltInEffects.Transform, BuiltInEffects.TransformParameters.Rotation, new(1920, 1080, 0));
        var custom = rotation with { EffectType = "example.external", Label = "Góc quay" };
        Assert.Equal("Góc quay", InspectorParameterText.Label(_english, custom));
        Assert.Equal("Góc quay", InspectorParameterText.Label(_spanish, custom));
    }
}
