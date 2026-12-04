using Rodaje.App.Localization;
using Rodaje.Export;

namespace Rodaje.App.Views.Export;

/// <summary>Display-only text. Preset names used for serialization, matching, and output files stay canonical.</summary>
internal static class ExportDialogText
{
    private const string Prefix = "Export.Dialog.";

    internal static string Get(UiText text, string key) => text.Get(Prefix + key);

    internal static string Format(UiText text, string key, params object[] arguments) => text.Format(Prefix + key, arguments);

    internal static string Number(UiText text, double value, int decimals = 1) =>
        value.ToString(decimals == 0 ? "0" : "0." + new string('#', decimals), text.NumberFormat).Replace('-', '−');

    internal static string Bytes(UiText text, long bytes) => bytes switch
    {
        < 1_000_000 => Number(text, Math.Max(1, bytes / 1000.0), 0) + " KB",
        < 1_000_000_000 => Number(text, bytes / 1e6, bytes < 10_000_000 ? 1 : 0) + " MB",
        _ => Number(text, bytes / 1e9, bytes < 100_000_000_000 ? 1 : 0) + " GB",
    };

    internal static (string Name, string Description) Preset(UiText text, ExportPreset preset) => preset.Origin switch
    {
        ExportPresetOrigin.Factory => (text.GetOr(Prefix + "Preset." + preset.Id + ".Name", preset.Name),
            text.GetOr(Prefix + "Preset." + preset.Id + ".Description", preset.Description)),
        ExportPresetOrigin.User => (preset.Name, Format(text, "Preset.UserDescription", preset.Description)),
        _ => (preset.Name, preset.Description),
    };

    internal static string? OutputNote(UiText text, OutputCheck check) => check switch
    {
        OutputCheck.Missing => Get(text, "Path.Missing"),
        OutputCheck.InvalidName => Get(text, "Path.InvalidName"),
        OutputCheck.FolderMissing => Get(text, "Path.FolderMissing"),
        OutputCheck.Exists => Get(text, "Path.Exists"),
        OutputCheck.FolderNotEmpty => Get(text, "Path.FolderNotEmpty"),
        _ => null,
    };
}
