using Rodaje.App.Localization;

namespace Rodaje.App.Services.Updates;

/// <summary>Offline update information shared by Preferences and the Help action.</summary>
internal sealed class UpdateDisplayText(UiText text)
{
    internal static UpdateDisplayText Current => new(UiText.Current);

    internal string Title => text.Get("Updates.SettingsTitle");

    internal string Help => text.Get("Updates.SettingsHelp");
}
