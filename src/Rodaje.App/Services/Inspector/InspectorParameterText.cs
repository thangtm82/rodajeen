using Rodaje.App.Localization;
using Rodaje.Core.Model;

namespace Rodaje.App.Services.Inspector;

// Localized projection only; the inspector still commits the original effect, parameter and interpolation IDs.
internal static class InspectorParameterText
{
    internal static string Label(UiText text, ParameterSpec spec) =>
        text.GetOr("Inspector.Parameter." + spec.EffectType + "." + spec.Name, spec.Label);

    internal static string EaseLabel(UiText text, Interpolation value, string fallback) =>
        text.GetOr("Inspector.Parameter.Ease." + value, fallback);

    internal static string EaseHelp(UiText text, Interpolation value) =>
        text.GetOr("Inspector.Parameter.Ease." + value + ".Help", KeyframeEase.Help(value));

    internal static string Blend(UiText text, string mode) =>
        text.GetOr("Inspector.Transform.Blend." + mode, EffectUi.BlendModeName(mode));

    internal static string Count(UiText text, int count) =>
        count == 1 ? text.Get("Inspector.Parameter.OneKeyframe") : text.Format("Inspector.Parameter.Keyframes", count);

    internal static string Number(UiText text, double value) =>
        Math.Round(value, 1).ToString("0.#", text.NumberFormat).Replace('-', '\u2212');
}
