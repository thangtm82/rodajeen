using Rodaje.App.Localization;
using Rodaje.App.Services.Format;

namespace Rodaje.App.Services.Settings;

/// <summary>Localized captions for appearance and new-project defaults. Selection and storage use canonical values.</summary>
internal sealed class PreferencesAppearanceText(UiText locale)
{
    internal string Get(string key) => locale.Get("Preferences.Appearance." + key);

    internal IReadOnlyList<string> Scales() => Personalization.Scales
        .Select(value => Format("Percent", value)).ToArray();

    internal IReadOnlyList<string> TimelineFonts() => Enum.GetValues<TimelineFontSize>()
        .Select(value => Get("Font." + value)).ToArray();

    internal IReadOnlyList<string> Aspects() => ProjectFormats.Aspects.Where(value => !value.Custom)
        .Select(value => value.Label + " · " + ProjectFormatText.AspectUse(locale, value)).ToArray();

    internal IReadOnlyList<string> FrameRates() => ProjectFormats.FrameRates
        .Select(value => ProjectFormatText.FramesPerSecond(locale, value.Rate)).ToArray();

    internal string Theme(ThemeDefinition theme) => theme.Name switch
    {
        Themes.GraphiteName => Get("Theme.Graphite"),
        Themes.LightName => Get("Theme.Light"),
        Themes.HighContrastName => Get("Theme.HighContrast"),
        Themes.CreamName => Get("Theme.Cream"),
        Themes.MidnightName => Get("Theme.Midnight"),
        Themes.TerminalName => Get("Theme.Terminal"),
        _ => Format("CustomTheme", theme.Name),
    };

    internal string Swatch(uint color, string fallback) => color switch
    {
        0xFFE8833A => Get("Swatch.Orange"),
        0xFFF2B134 => Get("Swatch.Amber"),
        0xFF7FB069 => Get("Swatch.Green"),
        0xFF2FB7A6 => Get("Swatch.Turquoise"),
        0xFF4F9DDE => Get("Swatch.Blue"),
        0xFF9B7FE0 => Get("Swatch.Violet"),
        0xFFE06A9B => Get("Swatch.Pink"),
        0xFFE5534B => Get("Swatch.Red"),
        _ => fallback,
    };

    internal string AccentAdjusted(uint color) => Format("AccentAdjusted", Personalization.ToHex(color));

    private string Format(string key, params object[] args) => locale.Format("Preferences.Appearance." + key, args);
}
