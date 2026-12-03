using Rodaje.App.Localization;
using Rodaje.Core.Model;

namespace Rodaje.App.Services.Inspector;

/// <summary>Display projection for filter controls. Option and parameter values still come from the effect model.</summary>
internal static class FilterControls
{
    internal static string OptionLabel(UiText text, string type, string option) =>
        text.GetOr(OptionKey(type, option), EffectUi.OptionLabel(option));

    internal static string ChoiceLabel(UiText text, string type, string option, string value) =>
        text.GetOr(OptionKey(type, option) + "." + value, EffectUi.ChoiceName(option, value));

    private static string OptionKey(string type, string option) => "Inspector.Filters.Option." + ((type, option) switch
    {
        (BuiltInEffects.Blur, BuiltInEffects.BlurOptions.Kind) => "blur.kind",
        (BuiltInEffects.Crop, BuiltInEffects.CropOptions.Aspect) => "crop.aspect",
        _ => option,
    });

    internal static bool IsParameterVisible(EffectInstance effect, string parameter)
    {
        string? Option(string name) => effect.Options.GetValueOrDefault(name);
        return (effect.Type, parameter) switch
        {
            (BuiltInEffects.Blur, BuiltInEffects.BlurParameters.Angle) => Option(BuiltInEffects.BlurOptions.Kind) == "directional",
            (BuiltInEffects.Blur, BuiltInEffects.BlurParameters.CenterX or BuiltInEffects.BlurParameters.CenterY)
                => Option(BuiltInEffects.BlurOptions.Kind) == "radial",
            (BuiltInEffects.ChromaticAberration, BuiltInEffects.ChromaticAberrationParameters.Angle)
                => Option(BuiltInEffects.ChromaticAberrationOptions.Mode) == "lateral",
            (BuiltInEffects.Mirror, BuiltInEffects.MirrorParameters.Tiles) => Option(BuiltInEffects.MirrorOptions.Mode) == "tiles",
            (BuiltInEffects.Mirror, BuiltInEffects.MirrorParameters.Axis) => Option(BuiltInEffects.MirrorOptions.Mode) != "tiles",
            _ => true,
        };
    }
}
