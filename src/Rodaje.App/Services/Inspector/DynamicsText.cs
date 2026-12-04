using Rodaje.App.Localization;
using Rodaje.Audio.Processing;

namespace Rodaje.App.Services.Inspector;

// Localized display only. Do not feed these numbers or labels back into the DSP or the project.
internal static class DynamicsText
{
    private const string Prefix = "Inspector.Dynamics.";

    internal static string Get(UiText text, string key) => text.Get(Prefix + key);

    internal static string Format(UiText text, string key, params object[] values) =>
        string.Format(text.NumberFormat, Get(text, key), values);

    internal static string Curve(UiText text, double threshold, double ratio, double knee) =>
        Format(text, "Curve.Summary", threshold,
            ratio >= CompressorSettings.InfiniteRatio ? "∞" : ratio.ToString("0.#", text.NumberFormat), knee);

    internal static string Meter(UiText text, double held, bool reduction, double floor) =>
        reduction
            ? string.Create(text.NumberFormat, $"{(held > 0.05 ? "−" : "")}{held:0.0}")
            : held > floor ? held.ToString("0.0", text.NumberFormat).Replace('-', '−') : "−∞";
}
