using Rodaje.App.Localization;
using Rodaje.Media.Export;

namespace Rodaje.App.Views.Export;

internal sealed record ExportFailureDisplay(string Title, string Message, ExportErrorAction Action, string? ActionText, string? TechnicalDetails, string? SourcePath);

// Jobs-panel display only. Still export and collaboration keep their own advice and message contracts.
internal static class ExportFailureText
{
    private const string Prefix = "Export.Failure.";

    internal static ExportFailureDisplay For(UiText text, ExportException error)
    {
        ArgumentNullException.ThrowIfNull(error);
        string? font = ExportErrorText.MissingFontFamily(error);
        bool isFont = ExportErrorText.IsMissingFont(error);
        string key = isFont ? "MissingFont" : error.Code switch
        {
            ExportErrorCode.MediaMissing => "MediaMissing",
            ExportErrorCode.DecodeFailed => "DecodeFailed",
            ExportErrorCode.ContentMissing => "ContentMissing",
            ExportErrorCode.EffectFailed => "EffectFailed",
            ExportErrorCode.GpuFailed => "GpuFailed",
            ExportErrorCode.EncoderMissing => "EncoderMissing",
            ExportErrorCode.EncoderRejected => "EncoderRejected",
            ExportErrorCode.EncoderFailed => "EncoderFailed",
            ExportErrorCode.DiskFull => "DiskFull",
            ExportErrorCode.OutputNotWritable => "OutputNotWritable",
            ExportErrorCode.InvalidSettings => "InvalidSettings",
            ExportErrorCode.Canceled => "Canceled",
            _ => "Unknown",
        };

        ExportErrorAction action = ExportErrorText.ActionFor(error);
        string advice = error.Code == ExportErrorCode.GpuFailed
            ? text.Format(Prefix + key + ".Advice", text.Get("Export.Dialog.Performance.Low"))
            : text.Get(Prefix + key + ".Advice");
        string? affected = isFont ? font : error.Culprit;
        string? sourcePath = error.Code is ExportErrorCode.MediaMissing or ExportErrorCode.DecodeFailed
            && !string.IsNullOrWhiteSpace(error.Culprit) ? error.Culprit : null;
        if (sourcePath is not null)
        {
            affected = FileName(sourcePath);
        }

        var lines = new List<string> { advice };
        if (affected is { Length: > 0 })
        {
            lines.Add(text.Format(Prefix + "AffectedItem", affected));
        }

        if (error.MediaFrame is { } sourceFrame)
        {
            lines.Add(text.Format(Prefix + "SourceFrame", sourceFrame));
        }

        if (error.Frame is { } outputFrame)
        {
            lines.Add(text.Format(Prefix + "OutputFrame", outputFrame));
        }

        // Keep the precise planning/destination reason visible: e.g. an image-sequence folder already has files.
        // The Copy technical details action always gets the untouched message, including any FFmpeg stderr.
        string? raw = string.IsNullOrWhiteSpace(error.Message) ? null : error.Message;
        if (raw is not null && error.Code is ExportErrorCode.OutputNotWritable or ExportErrorCode.InvalidSettings)
        {
            lines.Add(text.Format(Prefix + "TechnicalReason", raw));
        }

        return new(text.Get(Prefix + key + ".Title"), string.Join('\n', lines), action, ActionLabel(text, action, isFont), raw, sourcePath);
    }

    private static string? ActionLabel(UiText text, ExportErrorAction action, bool isFont) => action switch
    {
        ExportErrorAction.Retry => text.Get(Prefix + "Action.Retry"),
        ExportErrorAction.ContinueWithout => text.Get(Prefix + (isFont ? "Action.FallbackFont" : "Action.ContinueWithout")),
        ExportErrorAction.ChooseOutput => text.Get(Prefix + "Action.ChooseOutput"),
        ExportErrorAction.ChangeSettings => text.Get(Prefix + "Action.ChangeSettings"),
        ExportErrorAction.OpenPlugins => text.Get(Prefix + "Action.OpenPlugins"),
        _ => null,
    };

    private static string FileName(string path)
    {
        string stem = path.TrimEnd('/', '\\');
        int separator = Math.Max(stem.LastIndexOf('/'), stem.LastIndexOf('\\'));
        return stem.Length == 0 ? path : stem[(separator + 1)..];
    }
}
