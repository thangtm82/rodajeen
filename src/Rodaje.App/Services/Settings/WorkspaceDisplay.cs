using Rodaje.App.Localization;

namespace Rodaje.App.Services.Settings;

// Localized labels belong to the UI, not to workspace profiles or the Inspector's stored tab keys.
internal static class WorkspaceDisplay
{
    internal static string Name(WorkspaceProfile profile, UiText text) => WorkspaceProfiles.IsFactory(profile.Id)
        ? text.GetOr("Workspace.Factory." + profile.Id, profile.Name)
        : profile.Name;

    internal static string Get(UiText text, string key) => text.Get("Workspace." + key);

    internal static string Format(UiText text, string key, params object[] args) => text.Format("Workspace." + key, args);
}
