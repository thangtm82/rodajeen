using Rodaje.App.Localization;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;

namespace Rodaje.App.Services.Inspector;

// Session captions and display numbers; timing, sampling and curve presets retain their original values.
internal static class SpeedText
{
    private const string Prefix = "Inspector.Speed.";
    private static readonly Lazy<UiText> LegacySpanish = new(() => new UiText("es"));

    internal static UiText Spanish => LegacySpanish.Value;

    internal static string Get(UiText text, string key) => text.Get(Prefix + key);

    internal static string Format(UiText text, string key, params object[] values) =>
        string.Format(text.NumberFormat, Get(text, key), values);

    internal static string Rate(UiText text, double value) => SpeedMath.DisplayRate(value, text.NumberFormat);

    internal static string Rate(UiText text, Rational value) => Rate(text, value.ToDouble());

    internal static string Duration(UiText text, Time duration) => SpeedMath.DisplayDuration(duration, text.NumberFormat);

    internal static string Curve(UiText text, SpeedPreset? preset, bool custom) =>
        preset is { } value ? Get(text, "Preset." + value) : Get(text, custom ? "Curve.Custom" : "Curve.None");
}
