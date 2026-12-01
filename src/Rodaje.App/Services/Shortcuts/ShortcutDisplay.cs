using Rodaje.App.Localization;

namespace Rodaje.App.Services.Shortcuts;

// Display text is not stored in the binding registry or in user key maps.
internal static class ShortcutDisplay
{
    // Callers that do not own a UI session keep the legacy Spanish messages.
    private static readonly Lazy<UiText> SpanishText = new(() => new UiText("es"));
    internal static UiText LegacySpanish => SpanishText.Value;

    internal static (string Label, string Description, string Group) Describe(ShortcutAction action, UiText text) =>
        (Label(action.Id, action.Label, text),
            text.GetOr($"Shortcuts.Action.{action.Id}.Description", action.Description),
            Group(action.Group, text));

    internal static string Label(string actionId, string fallback, UiText text) =>
        text.GetOr($"Shortcuts.Action.{actionId}.Label", fallback);

    internal static string Preset(ShortcutPreset preset, UiText text) => preset switch
    {
        ShortcutPreset.Agile => text.Get("Shortcuts.Controls.Agile"),
        ShortcutPreset.Classic => text.Get("Shortcuts.Controls.Classic"),
        _ => ShortcutPresetNames.Display(preset),
    };

    internal static string Group(string group, UiText text) => group switch
    {
        ShortcutGroups.Playback => text.Get("Shortcuts.Group.Playback"),
        ShortcutGroups.Edit => text.Get("Shortcuts.Group.Edit"),
        ShortcutGroups.Timeline => text.Get("Shortcuts.Group.Timeline"),
        ShortcutGroups.Tools => text.Get("Shortcuts.Group.Tools"),
        ShortcutGroups.View => text.Get("Shortcuts.Group.View"),
        ShortcutGroups.File => text.Get("Shortcuts.Group.File"),
        _ => group,
    };
}
