using Rodaje.App.Localization;
using Rodaje.Export;
using Rodaje.Render.Export;

namespace Rodaje.App.Views.Export;

// UI projection only: the collaboration protocol still uses ExportText.State.
internal static class ExportJobsText
{
    internal static string QueuePosition(UiText text, int position, bool paused) =>
        text.Format(paused ? "Export.Jobs.QueuePositionPaused" : "Export.Jobs.QueuePosition", position);

    internal static string State(UiText text, ExportProgress progress) => progress.State switch
    {
        ExportJobState.Queued => text.Get("Export.Jobs.Waiting"),
        ExportJobState.Preparing => text.Get("Export.Jobs.Preparing"),
        ExportJobState.MeasuringLoudness => text.Get("Export.Jobs.MeasuringLoudness"),
        ExportJobState.MixingAudio => text.Get("Export.Jobs.MixingAudio"),
        ExportJobState.MeasuringLight => text.Get("Export.Jobs.MeasuringLight"),
        ExportJobState.Encoding when progress.PassCount > 1 => text.Format("Export.Jobs.Pass", progress.Pass, progress.PassCount),
        ExportJobState.Encoding => text.Get("Export.Jobs.Encoding"),
        ExportJobState.Finalizing => text.Get("Export.Jobs.Finalizing"),
        ExportJobState.Completed => text.Get("Export.Jobs.Completed"),
        ExportJobState.Failed => text.Get("Export.Jobs.Failed"),
        ExportJobState.Canceled => text.Get("Export.Jobs.Canceled"),
        _ => text.Get("Export.Jobs.Unknown"),
    };

    internal static string Status(UiText text, ExportProgress progress, string? measurement)
    {
        if (progress.State != ExportJobState.Completed)
        {
            return State(text, progress);
        }

        string elapsed = ExportText.Duration(progress.Elapsed);
        return measurement is null
            ? text.Format("Export.Jobs.CompletedIn", elapsed)
            : text.Format("Export.Jobs.CompletedInMeasured", elapsed, measurement);
    }

    internal static string Completion(UiText text, string title, TimeSpan elapsed, string? measurement) =>
        measurement is null
            ? text.Format("Export.Jobs.Completion", title, ExportText.Duration(elapsed))
            : text.Format("Export.Jobs.CompletionMeasured", title, ExportText.Duration(elapsed), measurement);

    internal static string? Measurement(UiText text, ContentLight? light, string? diagnostic) =>
        light is { } measured
            ? text.Format("Export.Jobs.MeasuredLight", measured.MaxCll, measured.MaxFall)
            : diagnostic;
}
