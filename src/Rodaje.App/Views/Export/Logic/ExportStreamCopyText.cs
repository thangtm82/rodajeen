using System.Globalization;
using Rodaje.App.Localization;
using Rodaje.Export.Running;
using Rodaje.Media.Export;

namespace Rodaje.App.Views.Export;

internal static class ExportStreamCopyText
{
    private const string Prefix = "Export.StreamCopy.";

    internal static string Describe(UiText text, StreamCopyDecision decision)
    {
        if (decision.Display is not { } display || text.GetOr(Prefix + display.Reason, "") is not { Length: > 0 } template)
        {
            return decision.Explanation;
        }

        string reason = string.Format(CultureInfo.InvariantCulture, template, [.. display.Arguments.Select(value => value switch
        {
            ExportCodec codec => ExportAdvancedText.Codec(text, codec),
            null => text.Get(Prefix + "NoNextKeyframe"),
            _ => value,
        })]);
        return decision.Copies ? reason : text.Format(Prefix + "Reencode", reason);
    }
}
