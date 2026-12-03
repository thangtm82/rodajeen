using Rodaje.App.Localization;

namespace Rodaje.App.Services.Inspector;

internal static class FilterPresetText
{
    // This appears in saved data and determines the filename and package ID. It is not translated UI copy.
    internal const string DefaultName = "Mi preset";

    internal static string SavedName(string? entered) => string.IsNullOrWhiteSpace(entered) ? DefaultName : entered.Trim();

    internal static string Summary(UiText text, int count) => count switch
    {
        0 => text.Get("Inspector.Filters.Preset.None"),
        1 => text.Get("Inspector.Filters.Preset.One"),
        _ => text.Format("Inspector.Filters.Preset.Many", count),
    };

    internal static string Source(UiText text, bool own, string packageName) =>
        own ? text.Get("Inspector.Filters.Preset.Personal") : packageName;
}
