using Rodaje.App.Localization;
using Rodaje.App.Services.Modules;
using Rodaje.App.Services.Format;

namespace Rodaje.App.Views.Vision;

internal sealed class VisionText(UiText text)
{
    internal static VisionText Current => new(UiText.Current);
    internal UiText Locale => text;
    internal string Get(string key) => text.Get("Vision." + key);
    internal string Format(string key, params object[] arguments) => text.Format("Vision." + key, arguments);
    internal string Cancel => text.Get("Operation.Cancel");
    internal string Action(string id) => text.Get("Shell.Menu.Action." + id);
    internal string Percent(double percent) => text.Format("Operation.Percent", percent);

    internal IReadOnlyList<(string Label, int Width, int Height)> Aspects =>
        [(Get("Vertical"), 9, 16), (Get("Square"), 1, 1), (Get("Portrait"), 4, 5)];

    internal ModuleActivityView Describe(ModuleJob? job, bool cancelRequested, string working)
    {
        ModuleActivityView activity = ModuleActivity.Describe(job, cancelRequested, working);
        if (cancelRequested || job?.IsCancelling == true)
        {
            return activity with { Text = Get("Cancelling") };
        }

        return job is null || (job.State == ModuleJobState.Waiting && job.Stage is null)
            ? activity with { Text = Get("Starting") } : activity;
    }

    internal string MatteSummary(int done, IReadOnlyList<string> skipped)
    {
        string reasons = string.Join(" ", skipped.GroupBy(r => r, StringComparer.Ordinal)
            .Select(g => g.Count() == 1 ? g.Key : Format("RepeatedReason", g.Key, g.Count())));
        if (done == 0)
        {
            return reasons;
        }

        string head = Format(done == 1 ? "OneReady" : "ManyReady", done);
        return skipped.Count == 0 ? head + "." : Format("Partial", head, skipped.Count, reasons);
    }

    internal string ReframePreview(ReframePlan plan)
    {
        string count = Format(plan.Keys.Count == 1 ? "OneKeyframe" : "ManyKeyframes", plan.Keys.Count);
        return double.IsNaN(plan.Inside) ? Format("ReframePreview", count)
            : Format("ReframeCoverage", count, Percent(plan.Inside * 100));
    }

    internal string ReframeDone(int count, int width, int height, bool reshape)
    {
        string keys = Format(count == 1 ? "OneKeyframe" : "ManyKeyframes", count);
        return reshape ? Format("ReframeDoneResized", keys, ProjectFormats.AspectName(width, height, text.NumberFormat)) : Format("ReframeDone", keys);
    }
}
