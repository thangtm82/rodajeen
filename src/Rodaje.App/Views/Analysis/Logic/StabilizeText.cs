using Rodaje.Analysis.Video;
using Rodaje.App.Localization;

namespace Rodaje.App.Views.Analysis;

internal sealed class StabilizeText(UiText locale)
{
    internal string Get(string key) => locale.Get("Analysis.Stabilize." + key);

    internal string Format(string key, params object[] values) => locale.Format("Analysis.Stabilize." + key, values);

    internal string Progress(int index, int total) => total == 1 ? Get("Analyzing") : Format("AnalyzingClip", index + 1, total);

    internal string Intensity(double value) => (value * 100).ToString("0", locale.NumberFormat) + " %";

    internal string Preview(IReadOnlyList<(string ClipId, string Key, MotionTrack Track)> analyses, double intensity, bool autoCrop)
    {
        MotionTrack track = analyses[0].Track;
        StabilizationResult result = track.Stabilize(new StabilizeOptions(intensity, autoCrop));
        double reliable = track.Motions.Count(m => m.Inliers > 0) / (double)Math.Max(1, track.Motions.Count - 1);
        string preview = Format("Preview",
            (result.ShakeBefore * track.Height).ToString("0.0", locale.NumberFormat),
            (result.ShakeAfter * track.Height).ToString("0.00", locale.NumberFormat),
            Percent(result.ShakeBefore > 0 ? 1 - (result.ShakeAfter / result.ShakeBefore) : 0),
            Percent(result.Zoom - 1),
            Percent(Math.Min(1, reliable)));
        return analyses.Count == 1 ? preview : Format("BatchPreview", preview, analyses.Count);
    }

    internal string Summary(int done, IReadOnlyList<string> skipped)
    {
        string reasons = string.Join(" ", skipped.GroupBy(reason => reason, StringComparer.Ordinal)
            .Select(group => group.Count() == 1 ? group.Key : Format("Repeated", group.Key, group.Count())));
        string head = Format(done == 1 ? "DoneOne" : "DoneMany", done);
        return skipped.Count == 0 ? head : Format("Partial", head, skipped.Count, reasons);
    }

    private string Percent(double value) => value.ToString("P0", locale.NumberFormat);
}
