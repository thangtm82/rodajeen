using System.Globalization;
using Rodaje.App.Localization;
using Rodaje.Media.Export;

namespace Rodaje.App.Views.Export;

internal static class ExportPreflightText
{
    private const string Prefix = "Export.Preflight.";

    internal static string Format(UiText text, string key, params object[] arguments) =>
        text.Format(Prefix + key, arguments);

    internal static string Problem(UiText? text, ExportProblem problem)
    {
        if (text is null || problem.Display is not { } display)
        {
            return problem.Message;
        }

        string template = text.GetOr(Prefix + display.Reason, "");
        return template.Length == 0 ? problem.Message : string.Format(CultureInfo.InvariantCulture, template,
            [.. display.Arguments.Select(value => DisplayValue(text, value))]);
    }

    private static object DisplayValue(UiText text, object value) => value switch
    {
        ExportContainer container => ExportAdvancedText.Container(text, container),
        ExportCodec codec => ExportAdvancedText.Codec(text, codec),
        IReadOnlyList<ExportCodec> codecs => string.Join(", ", codecs.Select(codec => ExportAdvancedText.Codec(text, codec))),
        RateControlMode.Abr => Format(text, "AverageBitrate"),
        RateControlMode mode => ExportAdvancedText.Rate(text, ExportChoices.RateChoiceOf(mode)),
        double number => ExportDialogText.Number(text, number, 3),
        _ => value,
    };
}
