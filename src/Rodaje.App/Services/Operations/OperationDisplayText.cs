using Rodaje.App.Localization;

namespace Rodaje.App.Services.Operations;

/// <summary>Localized presentation of a snapshot; operation state and producer-provided text are unchanged.</summary>
internal readonly record struct OperationDisplayText(string Percent, string Main, string Stalled)
{
    internal static OperationDisplayText For(UiText text, OperationSnapshot snapshot, bool includeMessage)
    {
        string percent = snapshot.Fraction is { } fraction
            ? text.Format("Operation.Percent", Math.Floor((fraction * 100) + 1e-9)) : "";
        string phase = snapshot.PhaseCount > 1 && snapshot.Phase >= 1
            ? snapshot.PhaseText.Length > 0
                ? text.Format("Operation.Phase.Detail", snapshot.Phase, snapshot.PhaseCount, snapshot.PhaseText)
                : text.Format("Operation.Phase", snapshot.Phase, snapshot.PhaseCount)
            : snapshot.PhaseText;
        List<string> parts = [];
        if (phase.Length > 0)
        {
            parts.Add(phase);
        }

        if (includeMessage && snapshot.Message.Length > 0 && snapshot.Message != phase)
        {
            parts.Add(snapshot.Message);
        }

        if (!snapshot.IsCancelling && !snapshot.IsFinished)
        {
            if (snapshot.Remaining is { } remaining)
            {
                parts.Add(Remaining(text, remaining));
            }
            else if (snapshot.Fraction is null && snapshot.Elapsed >= OperationProgress.MinElapsedForText)
            {
                parts.Add(text.Format("Operation.Elapsed", OperationText.Duration(snapshot.Elapsed)));
            }
        }

        string stalled = snapshot.IsStalled && !snapshot.IsCancelling
            ? text.Format("Operation.Stalled", OperationText.Duration(snapshot.SinceLastAdvance)) : "";
        return new(percent, string.Join(" · ", parts), stalled);
    }

    private static string Remaining(UiText text, TimeSpan duration)
    {
        (OperationTimeBand band, int value) = OperationText.EstimateRemaining(duration);
        return band switch
        {
            OperationTimeBand.AlmostFinished => text.Get("Operation.Remaining.Short"),
            OperationTimeBand.Seconds => text.Format("Operation.Remaining.Seconds", value),
            OperationTimeBand.AboutMinute => text.Get("Operation.Remaining.AboutMinute"),
            OperationTimeBand.Minutes => text.Format("Operation.Remaining.Minutes", value),
            _ => text.Format("Operation.Remaining.Hours", value / 60, value % 60),
        };
    }
}
