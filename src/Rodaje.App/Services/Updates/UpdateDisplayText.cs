using Rodaje.App.Localization;
using Rodaje.Packages;

namespace Rodaje.App.Services.Updates;

internal sealed record UpdateNotice(UpdateCheckStatus Status, string Title, string Detail, PublishedRelease? Release = null);

/// <summary>The strings shown after a check; does not change the release source, settings, or notification policy.</summary>
internal sealed class UpdateDisplayText(UiText text)
{
    internal static UpdateDisplayText Current => new(UiText.Current);

    internal string Get(string key) => text.Get("Updates." + key);

    internal string SettingsHelp => text.Format("Updates.SettingsHelp", text.Get("Shell.Menu.Top.Help"),
        text.Get("Shell.Menu.Action.help.checkUpdates"));

    internal UpdateNotice? Notice(UpdateCheckResult result, PackageVersion current, bool manual) => result.Status switch
    {
        UpdateCheckStatus.Available when result.Release is { } release => new(result.Status,
            text.Format("Updates.Available", release.Version), text.Format("Updates.AvailableDetail", current), release),
        UpdateCheckStatus.UpToDate when manual => new(result.Status, text.Format("Updates.UpToDate", current), Get("UpToDateDetail")),
        UpdateCheckStatus.Unavailable when manual => new(result.Status, Get("Unavailable"), Get("UnavailableDetail")),
        _ => null,
    };

    internal string BrowserFailure(PublishedRelease release, string diagnostic) =>
        text.Format("Updates.BrowserFailureDetail", release.Url.AbsoluteUri, diagnostic);
}
