using Rodaje.App.Localization;
using Rodaje.Core.Model;

namespace Rodaje.App.Services.Audio;

// Display projection only: keep the original preset object and its ID when applying or matching it.
internal static class AudioPresetText
{
    internal static string Name(AudioPreset preset, UiText text) =>
        text.GetOr($"AudioPreset.{preset.Id}.Name", preset.Name);

    internal static string Help(AudioPreset preset, UiText text) =>
        text.GetOr($"AudioPreset.{preset.Id}.Help", preset.Description);
}
