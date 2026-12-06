using Rodaje.App.Localization;

namespace Rodaje.App.Services.Crashes;

/// <summary>User-facing recovery guidance; technical exception messages stay in the report.</summary>
public static class UnexpectedErrorNotice
{
    public static string Title => UiText.Current.Get("Shell.Notice.Unexpected.Title");

    /// <summary>The effective reports folder, including an explicit portable data override.</summary>
    public static string ReportsFolder => CrashReporter.DefaultFolder;

    public static string Describe(string? reportPath) => Describe(reportPath, UiText.Current);

    internal static string Describe(string? reportPath, UiText ui) => string.IsNullOrWhiteSpace(reportPath)
        ? ui.Format("Shell.Notice.Unexpected.NoReport", ReportsFolder)
        : ui.Format("Shell.Notice.Unexpected.Report", reportPath);
}
