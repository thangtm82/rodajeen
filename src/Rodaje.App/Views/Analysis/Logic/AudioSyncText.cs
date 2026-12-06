using Rodaje.App.Localization;
using Rodaje.Core.Timing;

namespace Rodaje.App.Views.Analysis;

internal sealed class AudioSyncText(UiText locale)
{
    internal string Get(string key) => locale.Get("Analysis.Sync." + key);

    internal string Progress(int done, int total) => locale.Format("Analysis.Sync.Progress", done, total);

    internal string Shift(string clipName, Time shift, Rational frameRate)
    {
        long frames = (long)Math.Round(shift.ToSeconds() * frameRate.ToDouble());
        string sign = frames > 0 ? "+" : frames < 0 ? "−" : "";
        long magnitude = Math.Abs(frames);
        return locale.Format(magnitude == 1 ? "Analysis.Sync.OneFrame" : "Analysis.Sync.Frames", clipName, sign + magnitude.ToString(locale.NumberFormat));
    }

    internal string Result(string reference, IReadOnlyList<string> aligned, IReadOnlyList<string> unmatched)
    {
        string detail = locale.Format("Analysis.Sync.Reference", reference);
        if (aligned.Count > 0)
        {
            detail = locale.Format("Analysis.Sync.WithShifts", detail, string.Join(", ", aligned));
        }

        if (unmatched.Count > 0)
        {
            detail = locale.Format("Analysis.Sync.WithUnmatched", detail, string.Join(", ", unmatched));
        }

        return detail;
    }
}
