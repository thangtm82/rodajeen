using Rodaje.App.Localization;

namespace Rodaje.App.Services.Settings;

/// <summary>Display-only captions; brush keys, hex values and user-owned names are never translated.</summary>
internal sealed class ThemeEditorText(UiText locale)
{
    private const string Prefix = "Preferences.ThemeEditor.";

    internal string Get(string key) => locale.Get(Prefix + key);

    internal string Format(string key, params object[] args) => locale.Format(Prefix + key, args);

    internal string Slot(string key) => locale.GetOr(Prefix + "Slot." + key, Themes.Label(key));

    // The first slot's canonical brush key identifies each heading.
    internal string Group(string firstSlot, string fallback) => locale.GetOr(Prefix + "Group." + firstSlot, fallback);

    internal string Contrast(ThemeDefinition theme)
    {
        var issues = Themes.ContrastIssues(theme);
        return issues.Count == 0 ? Get("ContrastOk") : Format("ContrastFailed", string.Join("; ", issues.Select(issue =>
            Format("ContrastPair", Slot(issue.Foreground), Slot(issue.Background),
                issue.Ratio.ToString("0.0", locale.NumberFormat), issue.Minimum.ToString("0.0", locale.NumberFormat)))));
    }
}
