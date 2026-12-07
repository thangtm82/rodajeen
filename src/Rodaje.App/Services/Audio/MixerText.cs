using System.Globalization;
using Rodaje.App.Localization;
using Rodaje.Core.Model;

namespace Rodaje.App.Services.Audio;

// Presentation only. Bus names passed to Edits and all preset IDs and values stay canonical.
internal static class MixerText
{
    private static readonly string[] BeatKeys =
    [
        "Whole", "Half", "Quarter", "Eighth", "Sixteenth",
        "DottedHalf", "DottedQuarter", "DottedEighth", "QuarterTriplet", "EighthTriplet",
    ];

    internal static string Get(string key) => Get(UiText.Current, key);
    internal static string Get(UiText text, string key) => text.Get("Mixer." + key);
    internal static string Format(string key, params object[] args) => Format(UiText.Current, key, args);
    internal static string Format(UiText text, string key, params object[] args) => text.Format("Mixer." + key, args);

    internal static string StandardBusCaption(UiText text, string canonicalName) => canonicalName switch
    {
        "Voces" => Get(text, "Bus.Voices"),
        "Música" => Get(text, "Bus.Music"),
        "Efectos" => Get(text, "Bus.Effects"),
        _ => canonicalName,
    };

    internal static string StripCaption(UiText text, MixerStrip strip) =>
        strip.Kind == StripKind.Master ? Get(text, "Master") : strip.Name;

    internal static string Preset(UiText text, InsertPreset preset, bool help = false) =>
        text.GetOr("Mixer.Preset." + preset.Id + (help ? ".Help" : ".Name"),
            text.GetOr("AudioPreset." + preset.Id + (help ? ".Help" : ".Name"), help ? preset.Description : preset.Name));

    // Index order is the stored Delay.Division value. Do not sort by translated label.
    internal static IEnumerable<string> BeatLabels(UiText text) =>
        BeatKeys.Select(key => Get(text, "Delay." + key));

    internal static string Loudness(UiText text, double shortTerm, double integrated) =>
        Format(text, "Readout.Loudness", Lufs(text, shortTerm), Lufs(text, integrated));

    internal static string TruePeak(UiText text, double peak) =>
        Format(text, "Readout.Peak", double.IsFinite(peak) ? peak.ToString("+0.0;−0.0", text.NumberFormat) : "−∞");

    private static string Lufs(UiText text, double value) => double.IsFinite(value) && value > -70
        ? value.ToString("0.0", text.NumberFormat).Replace('-', '−') : "−∞";

    internal static string FaderDb(UiText text, double value) =>
        value <= MixerModel.FaderMinDb ? "−∞"
        : Math.Abs(value) < 0.05 ? 0d.ToString("0.0", text.NumberFormat)
        : (value > 0 ? "+" : "−") + Math.Abs(value).ToString("0.0", text.NumberFormat);

    internal static string Pan(UiText text, double value) =>
        Math.Abs(value) < 0.5 ? Get(text, "Pan.Center") : Format(text, value < 0 ? "Pan.Left" : "Pan.Right",
            Math.Round(Math.Abs(value)).ToString(CultureInfo.InvariantCulture));
}
