using Rodaje.App.Localization;
using Rodaje.Export;

namespace Rodaje.App.Services;

internal sealed class ShellNoticeText(UiText ui)
{
    internal (string Title, string Message) CloudOnly(string path) =>
        (ui.Get("Shell.Notice.Cloud.Title"), ui.Format("Shell.Notice.Cloud.Body", Path.GetFileName(path)));

    internal (string Title, string Message) ExportStarted(string title, ExportPerformance performance) =>
        (ui.Get("Shell.Notice.Export.Title"), ui.Format(
            performance == ExportPerformance.Fastest ? "Shell.Notice.Export.Fastest" : "Shell.Notice.Export.Background", title));

    internal string CopyReportLabel => ui.Get("Shell.Notice.Crash.Copy");
    internal string UncleanExitTitle => ui.Get("Shell.Notice.Crash.Title");

    internal EditorNotification ReportCopied(bool copied, string path, NotificationAction? recover)
    {
        if (!copied)
        {
            return new(NotificationSeverity.Warning, ui.Get("Shell.Notice.Crash.CopyFailed"),
                ui.Format("Shell.Notice.Crash.CopyFailedPath", path), recover);
        }

        return new(recover is null ? NotificationSeverity.Success : NotificationSeverity.Warning,
            ui.Get("Shell.Notice.Crash.Copied"),
            ui.Get(recover is null ? "Shell.Notice.Crash.Paste" : "Shell.Notice.Crash.PasteAndRecover"), recover);
    }
}
