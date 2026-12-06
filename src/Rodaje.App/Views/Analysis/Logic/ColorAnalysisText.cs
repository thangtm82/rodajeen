using Rodaje.Analysis.Video;
using Rodaje.App.Localization;

namespace Rodaje.App.Views.Analysis;

internal sealed class ColorAnalysisText(UiText locale)
{
    internal string Get(string key) => locale.Get("Analysis.Color." + key);

    internal string Title(bool levels) => locale.Get("Inspector.History.Action." + HistoryId(levels));

    internal static string HistoryId(bool levels) => levels ? "AnalysisAutoColor" : "AnalysisWhiteBalance";

    internal string Progress(int index, int total, bool single) =>
        single ? Get("Measuring") : Format("MeasuringClip", index + 1, total);

    internal string Failure(Exception error, string? mediaPath) =>
        error is FileNotFoundException { FileName: { Length: > 0 } file } && string.Equals(file, mediaPath, StringComparison.Ordinal)
        ? Format("MissingFile", file) : Format("ReadFailed", error.Message);

    internal string Result(ColorSettings settings, bool levels)
    {
        string temperature = SignedPercent(settings.Temperature);
        string tint = SignedPercent(settings.Tint);
        string exposure = settings.Exposure.ToString("+0.00;-0.00;0", locale.NumberFormat);
        return levels ? Format("ColorResult", temperature, tint, exposure, SignedPercent(settings.Contrast))
            : Format("WhiteBalanceResult", temperature, tint, exposure);
    }

    internal string Summary(int done, IReadOnlyList<string> skipped)
    {
        string reasons = string.Join(" ", skipped.GroupBy(reason => reason, StringComparer.Ordinal)
            .Select(group => group.Count() == 1 ? group.Key : Format("Repeated", group.Key, group.Count())));
        if (done == 0)
        {
            return reasons;
        }

        string head = Format(done == 1 ? "DoneOne" : "DoneMany", done);
        return skipped.Count == 0 ? head : Format("Partial", head, skipped.Count, reasons);
    }

    private string Format(string key, params object[] args) => locale.Format("Analysis.Color." + key, args);

    private string SignedPercent(double value) => (value * 100).ToString("+0;-0;0", locale.NumberFormat);
}
