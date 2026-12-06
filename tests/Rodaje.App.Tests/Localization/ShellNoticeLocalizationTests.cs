using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Crashes;
using Rodaje.Export;

namespace Rodaje.App.Tests.Localization;

public sealed class ShellNoticeLocalizationTests
{
    [Theory]
    [InlineData("en", "Cloud-only media", "not for thumbnails", "Exporting", "high-performance mode", "in the background", "Jobs")]
    [InlineData("es", "Medio en la nube", "no se descarga para las miniaturas", "Exportando", "con alto rendimiento", "en segundo plano", "Trabajos")]
    public void CloudOnlyAndExportKeepUserNamesAndSelectTheCorrectMode(string language,
        string cloudTitle, string thumbnailHint, string exportTitle, string highPerformance, string background, string jobs)
    {
        var text = new ShellNoticeText(new UiText(language));
        const string name = "Tấm bia {0}.mp4";
        var cloud = text.CloudOnly(Path.Combine("Private Đường dẫn", name));
        Assert.Equal(cloudTitle, cloud.Title);
        Assert.Contains(name, cloud.Message, StringComparison.Ordinal);
        Assert.Contains(thumbnailHint, cloud.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Private Đường dẫn", cloud.Message, StringComparison.Ordinal);

        var fast = text.ExportStarted(name, ExportPerformance.Fastest);
        var slow = text.ExportStarted(name, ExportPerformance.Background);
        Assert.Equal(exportTitle, fast.Title);
        Assert.Equal(exportTitle, slow.Title);
        Assert.Contains(highPerformance, fast.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(background, fast.Message, StringComparison.Ordinal);
        Assert.Contains(background, slow.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(highPerformance, slow.Message, StringComparison.Ordinal);
        Assert.Contains(name, fast.Message, StringComparison.Ordinal);
        Assert.Contains(name, slow.Message, StringComparison.Ordinal);
        Assert.Contains(jobs, fast.Message, StringComparison.Ordinal);
        Assert.Contains(jobs, slow.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("en", "Rodaje did not close properly", "Copy report", "2 times", "Report copied", "still recover", "Could not copy the report")]
    [InlineData("es", "Rodaje no se cerró bien", "Copiar informe", "2 veces", "Informe copiado", "se pueden recuperar todavía", "No se pudo copiar el informe")]
    public void PendingCrashAndClipboardNoticesRetainReportPathAndRecoveryAction(string language,
        string pendingTitle, string copy, string multiple, string copiedTitle, string recoverHint, string failedTitle)
    {
        var ui = new UiText(language);
        var text = new ShellNoticeText(ui);
        string path = Path.Combine("Private Đường dẫn", "Báo cáo {0}.txt");
        string relative = Path.Combine(CrashReporter.FolderName, "Báo cáo {0}.txt");
        string single = CrashReporter.DescribePending([path], ui);
        string many = CrashReporter.DescribePending(["older.txt", path], ui);
        Assert.Equal(pendingTitle, text.UncleanExitTitle);
        Assert.Equal(copy, text.CopyReportLabel);
        Assert.Contains(relative, single, StringComparison.Ordinal);
        Assert.DoesNotContain(multiple, single, StringComparison.Ordinal);
        Assert.Contains(multiple, many, StringComparison.Ordinal);
        Assert.Contains(relative, many, StringComparison.Ordinal);
        Assert.DoesNotContain("older.txt", many, StringComparison.Ordinal);
        Assert.DoesNotContain("Private Đường dẫn", single, StringComparison.Ordinal);
        Assert.DoesNotContain("Private Đường dẫn", many, StringComparison.Ordinal);

        bool recovered = false;
        var recover = new NotificationAction("Recover", () => recovered = true);
        EditorNotification success = text.ReportCopied(true, path, null);
        EditorNotification successWithRecovery = text.ReportCopied(true, path, recover);
        EditorNotification failure = text.ReportCopied(false, path, null);
        EditorNotification failureWithRecovery = text.ReportCopied(false, path, recover);
        Assert.Equal(copiedTitle, success.Title);
        Assert.Equal(copiedTitle, successWithRecovery.Title);
        Assert.Equal(failedTitle, failure.Title);
        Assert.Equal(failedTitle, failureWithRecovery.Title);
        Assert.Equal(NotificationSeverity.Success, success.Severity);
        Assert.Equal(NotificationSeverity.Warning, successWithRecovery.Severity);
        Assert.Equal(NotificationSeverity.Warning, failure.Severity);
        Assert.Equal(NotificationSeverity.Warning, failureWithRecovery.Severity);
        Assert.DoesNotContain(recoverHint, success.Message, StringComparison.Ordinal);
        Assert.Contains(recoverHint, successWithRecovery.Message, StringComparison.Ordinal);
        Assert.Contains(path, failure.Message, StringComparison.Ordinal);
        Assert.Contains(path, failureWithRecovery.Message, StringComparison.Ordinal);
        Assert.Null(success.Action);
        Assert.Null(failure.Action);
        Assert.Same(recover, successWithRecovery.Action);
        Assert.Same(recover, failureWithRecovery.Action);
        Assert.False(recovered);
        failureWithRecovery.Action!.Run();
        Assert.True(recovered);
    }
}
