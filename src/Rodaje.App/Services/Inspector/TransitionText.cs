using Rodaje.App.Localization;
using Rodaje.Core.Model;

namespace Rodaje.App.Services.Inspector;

// Presentation only: callers retain their original enum values, option IDs, and package references.
internal static class TransitionText
{
    private const string Prefix = "Inspector.Transition.";

    internal static string Get(UiText text, string key) => text.Get(Prefix + key);

    internal static string Format(UiText text, string key, params object[] values) =>
        string.Format(text.NumberFormat, Get(text, key), values);

    internal static string Alignment(UiText text, TransitionAlignment value) =>
        Get(text, "Alignment." + value);

    internal static string AlignmentHelp(UiText text, TransitionAlignment value) =>
        Get(text, "Alignment." + value + ".Help");

    internal static string Curve(UiText text, Interpolation? value) =>
        Get(text, "Curve." + (value ?? Interpolation.Linear));

    internal static string CurveHelp(UiText text, Interpolation? value) =>
        InspectorParameterText.EaseHelp(text, value ?? Interpolation.Linear);

    internal static string DefaultMessage(UiText text, string type, double seconds) =>
        type == BuiltInTransitions.Preset
            ? Format(text, "Default.Package", seconds)
            : Format(text, "Default.BuiltIn", EffectUi.Name(text, type), seconds);

    internal static string DurationMessage(UiText text, int changed) => changed switch
    {
        0 => Get(text, "Duration.Unchanged"),
        1 => Get(text, "Duration.One"),
        _ => Format(text, "Duration.Changed", changed),
    };
}
