using Rodaje.App.Localization;

namespace Rodaje.App.Services.Inspector;

/// <summary>View text looked up by the existing curve options and wheel parameter keys.</summary>
internal static class ColorToolText
{
    internal static string CurveLabel(UiText text, string option) => Curve(text, option, ".Label");

    internal static string CurveName(UiText text, string option) => Curve(text, option, ".Name");

    internal static string CurveHelp(UiText text, string option) => Curve(text, option, ".Help");

    internal static string WheelLabel(UiText text, string redParameter) => Wheel(text, redParameter, ".Label");

    internal static string WheelName(UiText text, string redParameter) => Wheel(text, redParameter, ".Name");

    private static string Curve(UiText text, string option, string suffix) =>
        text.GetOr("Inspector.ColorTools.Curve." + option + suffix, option);

    private static string Wheel(UiText text, string redParameter, string suffix) =>
        text.GetOr("Inspector.ColorTools.Wheel." + redParameter + suffix, redParameter);
}
