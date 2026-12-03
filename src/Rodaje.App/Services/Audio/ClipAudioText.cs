using Rodaje.App.Localization;
using Rodaje.App.Services.Inspector;
using Rodaje.Core.Model;

namespace Rodaje.App.Services.Audio;

// Translate display text without substituting labels for saved IDs or numeric targets.
internal static class ClipAudioText
{
    internal static string FadeShape(UiText text, string id, string fallback) =>
        text.GetOr("Inspector.Audio.FadeShape." + id, fallback);

    internal static string Target(UiText text, double lufs, string fallback)
    {
        string? key = lufs switch
        {
            -14 => "Streaming",
            -16 => "Podcast",
            -23 => "Broadcast",
            _ => null,
        };
        return key is null ? fallback : text.Format("Inspector.Audio.Target." + key, InspectorParameterText.Number(text, lufs));
    }

    internal static string Summary(UiText text, double gain, string unit, AudioPreset? preset, bool hasEffects, bool mixed)
    {
        string value = InspectorParameterText.Number(text, gain) + " " + unit;
        if (mixed)
        {
            return value + " · —";
        }

        return hasEffects ? value + " · " + (preset is null
            ? text.Get("Inspector.Audio.CustomSummary")
            : AudioPresetText.Name(preset, text)) : value;
    }
}
