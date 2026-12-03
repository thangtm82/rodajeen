using System.Text;
using Rodaje.App.Localization;
using Rodaje.App.Services.Inspector;
using Rodaje.Core.Effects;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;
using Rodaje.Packages.Content;
using Blur = Rodaje.Core.Model.BuiltInEffects.BlurParameters;

namespace Rodaje.App.Tests.Inspector;

public sealed class FilterControlLocalizationTests
{
    private readonly UiText _english = new("en");
    private readonly UiText _spanish = new("es");

    [Theory]
    [InlineData("en", "37.5", "Center X")]
    [InlineData("es", "37,5", "Centro X")]
    public void RadialBlurKeepsOptionsAndParameterValuesAcrossLocaleAndPreset(
        string language, string input, string centerLabel)
    {
        UiText text = language == "en" ? _english : _spanish;
        UiText other = language == "en" ? _spanish : _english;
        const string blur = BuiltInEffects.Blur;
        const string kind = BuiltInEffects.BlurOptions.Kind;
        ParameterSpec center = ParameterSpec.For(blur, Blur.CenterX, new(1920, 1080, 4));
        double model = center.ToModel(TypedNumber.Parse(input)!.Value);

        Assert.Equal(0.375, model);
        Assert.Equal(input, TypedNumber.Format(center.ToBox(model), center.Decimals, text.NumberFormat));
        Assert.Equal(centerLabel, InspectorParameterText.Label(text, center));

        var effect = new EffectInstance { Id = "effect", Type = blur };
        effect.Parameters[center.Name] = new Parameter { Value = model };

        OptionDefinition option = EffectRegistry.Find(blur)!.Options.Single(o => o.Name == kind);
        int radial = option.Choices.IndexOf("radial");
        Assert.Equal(text.Get("Inspector.Filters.Option.blur.kind.radial"),
            FilterControls.ChoiceLabel(text, blur, option.Name, option.Choices[radial]));
        Assert.Equal(language == "en" ? "Type" : "Tipo", FilterControls.OptionLabel(text, blur, kind));

        effect.Options[kind] = option.Choices[radial];
        Assert.True(FilterControls.IsParameterVisible(effect, Blur.CenterX));
        Assert.True(FilterControls.IsParameterVisible(effect, Blur.CenterY));
        Assert.False(FilterControls.IsParameterVisible(effect, Blur.Angle));

        string json = FilterPresetFile.ToJson("propios.radial", "Sắc ấm", [effect], Time.Zero);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        FilterPreset preset = ContentReaders.ReadFilter(stream);
        Assert.Equal("Sắc ấm", preset.Name);
        EffectInstance restored = Assert.Single(FilterPresetFile.ToInstances(preset));
        Assert.Equal(blur, restored.Type);
        Assert.Equal("radial", restored.Options[kind]);
        Assert.Equal(model, restored.Parameters[Blur.CenterX].Value);
        Assert.NotEqual(centerLabel, InspectorParameterText.Label(other, center));
        Assert.True(FilterControls.IsParameterVisible(restored, Blur.CenterX));
        restored.Options[kind] = "directional";
        Assert.False(FilterControls.IsParameterVisible(restored, Blur.CenterX));
        Assert.True(FilterControls.IsParameterVisible(restored, Blur.Angle));
    }

    [Fact]
    public void RatiosRemainLiteralAndCommonChoicesFollowTheSelectedLanguage()
    {
        const string crop = BuiltInEffects.Crop;
        const string aspect = BuiltInEffects.CropOptions.Aspect;
        Assert.Equal("Free", FilterControls.ChoiceLabel(_english, crop, aspect, "free"));
        Assert.Equal("Libre", FilterControls.ChoiceLabel(_spanish, crop, aspect, "free"));
        foreach (string ratio in EffectRegistry.CropAspects.Skip(1))
        {
            Assert.Equal(ratio, FilterControls.ChoiceLabel(_english, crop, aspect, ratio));
            Assert.Equal(ratio, FilterControls.ChoiceLabel(_spanish, crop, aspect, ratio));
        }

        Assert.Equal("Inside effect masks", FilterControls.ChoiceLabel(_english, BuiltInEffects.Blur, BuiltInEffects.RegionOptions.Region, "inside"));
        Assert.Equal("Modo", FilterControls.OptionLabel(_spanish, BuiltInEffects.Mirror, BuiltInEffects.MirrorOptions.Mode));
    }
}
