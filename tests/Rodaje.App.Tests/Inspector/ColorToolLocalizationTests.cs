using System.Text;
using Rodaje.App.Localization;
using Rodaje.App.Services.Inspector;
using Rodaje.Core.Effects;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;
using Rodaje.Packages.Content;
using O = Rodaje.Core.Model.BuiltInEffects.CurvesOptions;
using W = Rodaje.Core.Model.BuiltInEffects.ColorWheelsParameters;

namespace Rodaje.App.Tests.Inspector;

public sealed class ColorToolLocalizationTests
{
    private readonly UiText _english = new("en");
    private readonly UiText _spanish = new("es");

    [Fact]
    public void AllSevenCurveControlsUseTheOriginalOptionKeys()
    {
        const string tone = "0,0;0.25,0.375;1,1";
        const string adjust = "0.125,0.625;0.625,0.375";
        var effect = new EffectInstance { Id = "curves", Type = BuiltInEffects.Curves };
        foreach (string option in new[] { O.Master, O.Red, O.Green, O.Blue, O.HueHue, O.HueSaturation, O.LumaSaturation })
        {
            foreach (UiText locale in new[] { _english, _spanish })
            {
                string prefix = "Inspector.ColorTools.Curve." + option;
                Assert.Equal(locale.Raw(prefix + ".Label"), ColorToolText.CurveLabel(locale, option));
                Assert.Equal(locale.Raw(prefix + ".Name"), ColorToolText.CurveName(locale, option));
                Assert.Equal(locale.Raw(prefix + ".Help"), ColorToolText.CurveHelp(locale, option));
            }

            effect.Options[option] = option is O.HueHue or O.HueSaturation or O.LumaSaturation
                ? HueCurve.Parse(adjust, option != O.LumaSaturation).Format()
                : ToneCurve.Parse(tone).Format();
        }

        Assert.Equal("Hue › hue", ColorToolText.CurveLabel(_english, O.HueHue));
        Assert.Equal("Tono › tono", ColorToolText.CurveLabel(_spanish, O.HueHue));
        string json = FilterPresetFile.ToJson("propios.curves", "Đường cong", [effect], Time.Zero);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        EffectInstance restored = Assert.Single(FilterPresetFile.ToInstances(ContentReaders.ReadFilter(stream)));
        Assert.Equal(7, restored.Options.Count);
        Assert.Equal(tone, restored.Options[O.Master]);
        Assert.Equal(adjust, restored.Options[O.HueHue]);
        Assert.Equal(adjust, restored.Options[O.LumaSaturation]);
        Assert.True(HueCurve.Parse(restored.Options[O.HueHue], periodic: true).IsPeriodic);
        Assert.False(HueCurve.Parse(restored.Options[O.LumaSaturation], periodic: false).IsPeriodic);
    }

    [Fact]
    public void WheelCaptionsAreBoundToTheUnchangedRgbParameterTriples()
    {
        Assert.Equal<string>([W.LiftRed, W.GammaRed, W.GainRed, W.OffsetRed], WheelMath.Wheels.Select(w => w.Red));
        Assert.Equal("Midtones", ColorToolText.WheelLabel(_english, W.GammaRed));
        Assert.Equal("Medios", ColorToolText.WheelLabel(_spanish, W.GammaRed));
        foreach ((string red, string green, string blue, double scale) in WheelMath.Wheels)
        {
            foreach (UiText locale in new[] { _english, _spanish })
            {
                string prefix = "Inspector.ColorTools.Wheel." + red;
                Assert.Equal(locale.Raw(prefix + ".Label"), ColorToolText.WheelLabel(locale, red));
                Assert.Equal(locale.Raw(prefix + ".Name"), ColorToolText.WheelName(locale, red));
            }

            var definition = EffectRegistry.Find(BuiltInEffects.ColorWheels)!;
            Assert.NotNull(definition.FindParameter(red));
            Assert.NotNull(definition.FindParameter(green));
            Assert.NotNull(definition.FindParameter(blue));
            (double r, double g, double b) = WheelMath.Tint(0.25, 0.375, scale);
            (double x, double y) = WheelMath.Position(r, g, b, scale);
            Assert.Equal(0.25, x, 8);
            Assert.Equal(0.375, y, 8);
        }
    }
}
