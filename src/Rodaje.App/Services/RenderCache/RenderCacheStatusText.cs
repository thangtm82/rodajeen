using Rodaje.App.Localization;
using Rodaje.App.Services.Inspector;
using Rodaje.Core.Timing;

namespace Rodaje.App.Services.RenderCache;

/// <summary>Lo que dice la fila del render en caché en Trabajos.</summary>
public static class RenderCacheStatusText
{
    public static string Describe(RenderCacheStatus status, Rational rate) => DescribeLocalized(JobsText.Spanish, status, rate);

    internal static string DescribeLocalized(UiText text, RenderCacheStatus status, Rational rate)
    {
        ArgumentNullException.ThrowIfNull(status);
        string now = status.State switch
        {
            RenderCacheState.Working when status.Current is { } work =>
                JobsText.Format(text, work.Count == 1 ? "Render.Working.One" : "Render.Working.Many",
                    Time.FromFrames(work.FirstFrame, rate).ToSeconds().ToString("0.#", text.NumberFormat), work.Count),
            RenderCacheState.Paused => JobsText.Get(text, "Render.Paused"),
            RenderCacheState.Waiting => JobsText.Get(text, "Render.Waiting"),
            RenderCacheState.Blocked => JobsText.Get(text, "Render.Blocked"),
            _ => JobsText.Get(text, "Render.Idle"),
        };
        var parts = new List<string> { now };
        if (status.Pending > 0)
        {
            parts.Add(JobsText.Format(text, status.Pending == 1 ? "Render.Pending.One" : "Render.Pending.Many", status.Pending));
        }

        if (status.Completed > 0)
        {
            parts.Add(JobsText.Format(text, status.Completed == 1 ? "Render.Completed.One" : "Render.Completed.Many", status.Completed));
        }

        if (status.Failed > 0)
        {
            parts.Add(JobsText.Format(text, status.Failed == 1 ? "Render.Failed.One" : "Render.Failed.Many", status.Failed));
        }

        return string.Join(" · ", parts);
    }
}
