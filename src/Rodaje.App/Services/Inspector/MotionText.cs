using Rodaje.App.Localization;
using Rodaje.Core.Effects;

namespace Rodaje.App.Services.Inspector;

internal static class MotionText
{
    internal static string Name(UiText text, MotionPreset preset) =>
        text.GetOr("Inspector.Motion.Preset." + preset.Id + ".Name", preset.Name);

    internal static string Help(UiText text, MotionPreset preset) =>
        text.GetOr("Inspector.Motion.Preset." + preset.Id + ".Help", preset.Description);

    internal static string EmptyGraph(UiText text, ParameterSpec? spec) =>
        spec is null ? text.Get("Inspector.Graph.NoClip")
            : text.Format("Inspector.Graph.NoKeys", InspectorParameterText.Label(text, spec));
}
