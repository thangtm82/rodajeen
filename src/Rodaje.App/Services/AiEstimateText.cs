using Rodaje.App.Localization;

namespace Rodaje.App.Services;

// Shared display buckets; the estimator, measured rates and scheduler are unchanged.
internal static class AiEstimateText
{
    internal static string Duration(UiText text, double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0) return text.Get("AiEstimate.Unknown");
        if (seconds < 10) return text.Get("AiEstimate.Few");
        if (seconds < 90) return text.Format("AiEstimate.Seconds", Math.Round(seconds / 5) * 5);
        double minutes = seconds / 60;
        if (minutes < 60) return text.Format("AiEstimate.Minutes", Math.Round(minutes));
        int hours = (int)(minutes / 60);
        int rest = (int)Math.Round((minutes - hours * 60) / 10) * 10;
        if (rest == 60) (hours, rest) = (hours + 1, 0);
        return rest == 0 ? text.Format("AiEstimate.Hours", hours) : text.Format("AiEstimate.HoursMinutes", hours, rest);
    }
}
