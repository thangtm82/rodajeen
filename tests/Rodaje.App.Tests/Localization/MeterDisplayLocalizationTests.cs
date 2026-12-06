using Rodaje.App.Localization;
using Rodaje.App.Services.Audio;

namespace Rodaje.App.Tests.Localization;

public sealed class MeterDisplayLocalizationTests
{
    [Theory]
    [InlineData("en", "+3.0", "−18.5", "−70.0", "+1.5", "Integrated since the last reset", "Clear master gain")]
    [InlineData("es", "+3,0", "−18,5", "−70,0", "+1,5", "Integrada desde el último clic", "Quitar la ganancia maestra")]
    public void MeterReadoutsUseTheLocaleAndKeepSaturationFloorAndCachedStrings(string language,
        string maximum, string reading, string nearFloor, string masterGain, string integratedCaption, string clear)
    {
        var ui = new UiText(language);
        var text = new MeterDisplayText(ui);
        Assert.Equal(maximum, text.Readout(11.0));
        Assert.Equal(maximum, text.Readout(double.PositiveInfinity));
        Assert.Equal(reading, text.Readout(-18.5));
        Assert.Equal(nearFloor, text.Readout(-69.99));
        Assert.Equal("−∞", text.Readout(-70.0));
        Assert.Equal("−∞", text.Readout(double.NaN));
        Assert.Equal("−∞", text.Readout(double.NegativeInfinity));
        Assert.Same(text.Readout(-18.5), text.Readout(-18.501));
        Assert.Equal("I " + reading, text.Integrated(-18.5));
        Assert.Same(text.Integrated(-18.5), text.Integrated(-18.501));

        string tip = text.LoudnessTip(0, double.NegativeInfinity, -18.5, 1.5);
        Assert.Contains(integratedCaption + ": " + reading, tip, StringComparison.Ordinal);
        Assert.Contains("−∞", tip, StringComparison.Ordinal);
        Assert.Contains(masterGain + " dB", tip, StringComparison.Ordinal);
        Assert.Equal(6, tip.Split('\n').Length);
        Assert.Equal(clear + " (" + masterGain + " dB)", text.MasterGainItem(1.5));
        Assert.DoesNotContain("dB", text.MasterGainItem(0), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("en", "−21.5", "−1 dBTP", "social media and streaming")]
    [InlineData("es", "−21,5", "−1 dBTP", "redes y streaming")]
    public void MixFeedbackAndTargetsLocalizeOnlyTheDisplay(string language, string value, string limit, string streaming)
    {
        var ui = new UiText(language);
        double peakLimit = LoudnessNormalizer.MaxTruePeakDbtp;
        Assert.Equal(-1, peakLimit);
        Assert.DoesNotContain(limit, MeterDisplayText.NormalizedMix(ui, -21.5, 1.5, false, peakLimit), StringComparison.Ordinal);
        string limited = MeterDisplayText.NormalizedMix(ui, -21.5, 1.5, true, peakLimit);
        Assert.Contains(value + " LUFS", limited, StringComparison.Ordinal);
        Assert.Contains(limit, limited, StringComparison.Ordinal);

        Assert.Equal(new[] { -14.0, -16.0, -23.0 }, LoudnessNormalizer.Targets.Select(t => t.Lufs));
        var target = LoudnessNormalizer.Targets[0];
        Assert.Equal("−14 LUFS · " + streaming, ClipAudioText.Target(ui, target.Lufs, target.Name));
        Assert.Equal(-21.5, LoudnessNormalizer.ParseTarget(value));
    }
}
