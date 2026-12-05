using Rodaje.App.Localization;
using Rodaje.Export;

namespace Rodaje.App.Views.Export;

internal static class ProjectBatchText
{
    private const string Prefix = "Export.Batch.";

    internal static string Format(UiText text, string key, params object[] arguments) => text.Format(Prefix + key, arguments);

    internal static string Preset(UiText text, ExportPreset? preset) => preset is null
        ? ExportDialogText.Get(text, "Preset.Custom.Name") : ExportDialogText.Preset(text, preset).Name;

    internal static string SkipLine(UiText text, ProjectBatchSkip skip)
    {
        string name = Path.GetFileName(skip.ProjectPath);
        string problem = skip.Reason == ProjectBatchSkipReason.ReadFailed
            ? Format(text, "ReadFailed", skip.Problem)
            : text.GetOr(Prefix + skip.Reason, skip.Problem);
        return Format(text, "SkipLine", string.IsNullOrWhiteSpace(name) ? Format(text, "UnnamedFile") : name, problem);
    }

    internal static string Summary(UiText text, int count, string preset) =>
        Format(text, count == 1 ? "OneProject" : "ManyProjects", count, preset) + " " + Format(text, "Instructions");

    internal static string Queued(UiText text, int count, int skipped)
    {
        string queued = Format(text, count == 1 ? "OneQueued" : "ManyQueued", count);
        return skipped == 0 ? queued : queued + " " + Format(text, skipped == 1 ? "OneSkipped" : "ManySkipped", skipped);
    }
}
