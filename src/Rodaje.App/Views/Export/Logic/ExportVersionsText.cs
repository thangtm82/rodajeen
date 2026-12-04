using Rodaje.App.Localization;
using Rodaje.Export;

namespace Rodaje.App.Views.Export;

internal static class ExportVersionsText
{
    private const string Prefix = "Export.Versions.";

    internal static string Format(UiText text, string key, params object[] arguments) =>
        text.Format(Prefix + key, arguments);

    internal static string Quote(UiText text, string value) => Format(text, "Quote", value);

    internal static string Queued(UiText text, int count) => Format(text, count == 1 ? "OneQueued" : "ManyQueued", count);

    internal static (string Name, string Description, string? Source, string AccessibleName) Preset(
        UiText text, ExportPreset preset, bool showOrigin)
    {
        (string name, string description) = ExportDialogText.Preset(text, preset);
        if (preset is { Origin: ExportPresetOrigin.Factory } && preset.Id == ExportPresets.Vertical.Id)
        {
            description = Format(text, "VerticalDescription");
        }

        string? source = showOrigin ? Format(text, "Origin." + preset.Origin) : null;
        if (!string.Equals(name, preset.Name, StringComparison.Ordinal))
        {
            description = Format(text, "DescriptionWithSuffix", description, preset.Name);
        }

        return (name, description, source, source is null ? name : Format(text, "AccessibleName", name, source));
    }
}
