using Rodaje.App.Localization;

namespace Rodaje.App.Services.Settings;

internal sealed class PersonalProfileText(UiText locale)
{
    private const string Prefix = "Preferences.Profile.";

    internal string Get(string key) => locale.Get(Prefix + key);

    internal string Format(string key, params object[] args) => locale.Format(Prefix + key, args);

    internal string ImportIssue(ProfileImportIssue issue) => issue.Reason == ProfileImportReason.Unreadable
        ? Format("Unreadable", issue.FileName, issue.Detail ?? "")
        : Format("Invalid", issue.FileName);
}
