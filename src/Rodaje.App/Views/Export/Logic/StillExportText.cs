using Rodaje.App.Localization;
using Rodaje.Media.Export;

namespace Rodaje.App.Views.Export;

internal static class StillExportText
{
    private const string Prefix = "Export.Still.";

    internal static string Format(UiText text, string key, params object[] arguments) => text.Format(Prefix + key, arguments);

    internal static ExportErrorView Error(UiText? text, ExportException error)
    {
        ExportErrorView legacy = ExportErrorText.For(error);
        if (text is null)
        {
            return legacy;
        }

        bool missingFont = ExportErrorText.IsMissingFont(error);
        string key = missingFont ? "MissingFont" : error.Code.ToString();
        string title = text.GetOr(Prefix + "Error." + key, Format(text, "ExportFailed"));
        string message = error.Code switch
        {
            ExportErrorCode.DecodeFailed => Format(text, "DecodeAdvice"),
            ExportErrorCode.MediaMissing => Format(text, "RelinkAdvice"),
            _ => "",
        };
        if (legacy.Action == ExportErrorAction.ContinueWithout)
        {
            string advice = missingFont ? "FontAdvice" : error.Code == ExportErrorCode.EffectFailed ? "EffectAdvice" : "ContinueAdvice";
            message = Format(text, advice);
        }

        var lines = new List<string>();
        if (message.Length != 0)
        {
            lines.Add(message);
        }

        if (error.Culprit is { Length: > 0 } culprit)
        {
            lines.Add(Format(text, "AffectedItem", ExportErrorText.CulpritName(culprit)));
        }

        if (error.MediaFrame is { } sourceFrame)
        {
            lines.Add(Format(text, "SourceFrame", sourceFrame));
        }

        if (error.Frame is { } outputFrame)
        {
            lines.Add(Format(text, "OutputFrame", outputFrame));
        }

        if (!string.IsNullOrWhiteSpace(error.Message))
        {
            lines.Add(error.Message);
        }

        return legacy with
        {
            Title = title,
            Message = string.Join("\n", lines),
            ActionText = legacy.Action == ExportErrorAction.ContinueWithout ? Format(text, "ContinueWithout") : legacy.ActionText,
        };
    }
}
