using Rodaje.App.Localization;
using Rodaje.Export;

namespace Rodaje.App.Views.Export;

internal static class ExportQueueRecoveryText
{
    private const string Prefix = "Export.QueueRecovery.";

    internal static string Get(UiText text, string key) => text.Get(Prefix + key);

    private static string Format(UiText text, string key, params object[] arguments) => text.Format(Prefix + key, arguments);

    internal static string? Notice(UiText text, ExportQueueStore store)
    {
        string? summary = store.LoadIssue switch
        {
            ExportQueueLoadIssue.TemporarilyUnreadable => Get(text, "TemporarilyUnreadable"),
            ExportQueueLoadIssue.DamagedEntries => Format(text, store.Skipped == 1 ? "OneDamaged" : "ManyDamaged", store.Skipped),
            ExportQueueLoadIssue.DamagedFile => Get(text, "DamagedFile"),
            _ => null,
        };

        return summary is not null && store.DamagedPath is { } path
            ? summary + " " + Format(text, "BackupPath", path) : summary;
    }

    internal static string Summary(UiText text, IReadOnlyList<(ExportRequest Request, bool ContinueWithoutMissing)> pending)
    {
        string names = string.Join(", ", pending.Take(3).Select(p => Format(text, "Quote", Path.GetFileName(p.Request.OutputPath))))
            + (pending.Count > 3 ? "…" : "");
        return Format(text, pending.Count == 1 ? "OnePending" : "ManyPending", pending.Count, names)
            + " " + Get(text, "RestartNote");
    }
}
