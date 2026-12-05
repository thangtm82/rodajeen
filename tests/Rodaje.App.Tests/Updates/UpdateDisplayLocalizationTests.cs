using Rodaje.App.Localization;
using Rodaje.App.Services.Settings;
using Rodaje.App.Services.Updates;
using Rodaje.Packages;

namespace Rodaje.App.Tests.Updates;

[Collection("StillImageDefaults")]
public sealed class UpdateDisplayLocalizationTests
{
    [Theory]
    [InlineData("en", "Rodaje 1.2.0 is available from the original project", "View release notes", "Later", "Technical details:")]
    [InlineData("es", "Rodaje 1.2.0 disponible en el proyecto original", "Ver novedades", "Más tarde", "Detalles técnicos:")]
    public async Task AvailableNoticeKeepsUpstreamDestinationAndDismissedTag(string language, string title,
        string notes, string later, string details)
    {
        var current = PackageVersion.Parse("1.1.0");
        var notices = new UpdateDisplayText(new UiText(language));
        var settings = new AppSettings();
        var checker = new UpdateChecker(new FakeReleaseSource("""
            { "tag_name": "v1.2.0", "html_url": "https://example.invalid/releases/v1.2.0" }
            """), current);

        UpdateCheckResult result = await checker.CheckAsync(settings, manual: false);
        var available = Assert.IsType<UpdateNotice>(notices.Notice(result, current, manual: false));
        Assert.Equal(UpdateCheckStatus.Available, available.Status);
        Assert.Equal(title, available.Title);
        Assert.Contains("1.1.0", available.Detail);
        Assert.Equal(notes, notices.Get("ReleaseNotes"));
        Assert.Equal(later, notices.Get("Later"));
        var release = Assert.IsType<PublishedRelease>(available.Release);
        const string target = "https://github.com/Dathinel/rodaje/releases/tag/v1.2.0";
        Assert.Equal(target, release.Url.AbsoluteUri);
        const string raw = "Dự án {1}: browser unavailable";
        string failure = notices.BrowserFailure(release, raw);
        Assert.Contains(target, failure);
        Assert.EndsWith(details + " " + raw, failure, StringComparison.Ordinal);

        UpdateChecker.Dismiss(settings, release);
        Assert.Equal("v1.2.0", settings.DismissedUpdateVersion);
        settings.LastUpdateCheck = null;
        UpdateCheckResult dismissed = await checker.CheckAsync(settings, manual: false);
        Assert.Equal(UpdateCheckStatus.Dismissed, dismissed.Status);
        Assert.Null(notices.Notice(dismissed, current, manual: false));
        UpdateCheckResult manuallyRequested = await checker.CheckAsync(settings, manual: true);
        Assert.Equal(target, notices.Notice(manuallyRequested, current, manual: true)?.Release?.Url.AbsoluteUri);
    }

    [Theory]
    [InlineData("en", "Current version: 1.1.0", "Couldn’t check for updates", "Help › Check for updates…")]
    [InlineData("es", "Versión actual: 1.1.0", "No se pudo comprobar si hay actualizaciones", "Ayuda › Buscar actualizaciones...")]
    public void ManualFeedbackAndPreferenceHelpUseTheSameMenuCaption(string language, string currentTitle, string unavailableTitle, string menuPath)
    {
        var text = new UpdateDisplayText(new UiText(language));
        var current = PackageVersion.Parse("1.1.0");
        var upToDate = new UpdateCheckResult(UpdateCheckStatus.UpToDate);
        var unavailable = new UpdateCheckResult(UpdateCheckStatus.Unavailable);
        Assert.Null(text.Notice(upToDate, current, manual: false));
        Assert.Null(text.Notice(unavailable, current, manual: false));
        Assert.Null(text.Notice(new(UpdateCheckStatus.Skipped), current, manual: true));
        Assert.Null(text.Notice(new(UpdateCheckStatus.Available), current, manual: true));
        Assert.Equal(currentTitle, text.Notice(upToDate, current, manual: true)?.Title);
        Assert.Equal(unavailableTitle, text.Notice(unavailable, current, manual: true)?.Title);
        Assert.Null(text.Notice(upToDate, current, manual: true)?.Release);
        Assert.Null(text.Notice(unavailable, current, manual: true)?.Release);
        Assert.Contains("Dathinel/rodaje", text.SettingsHelp);
        Assert.Contains(menuPath, text.SettingsHelp);
        Assert.Contains("24", text.SettingsHelp);
    }

    private sealed class FakeReleaseSource(string json) : IReleaseSource
    {
        public Task<string> GetLatestReleaseJsonAsync(CancellationToken cancellationToken) => Task.FromResult(json);
    }
}
