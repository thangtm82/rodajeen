using Rodaje.App.Localization;
using Rodaje.Core.Effects;
using Rodaje.Core.Model;
using O = Rodaje.Core.Model.BuiltInEffects.MaskOptions;

namespace Rodaje.App.Services.Inspector;

// Never feed localized captions back into the project, matte references, targets or geometry.
internal static class MaskText
{
    private const string Prefix = "Inspector.Masks.";

    internal static string Get(UiText text, string key) => text.Get(Prefix + key);

    internal static string Format(UiText text, string key, params object[] values) =>
        string.Format(text.NumberFormat, Get(text, key), values);

    internal static string Shape(UiText text, string shape) =>
        text.GetOr(Prefix + "Shape." + shape, Get(text, "Shape.rectangle"));

    internal static string Mode(UiText text, string mode) =>
        text.GetOr(Prefix + "Mode." + mode, Get(text, "Mode.intersect"));

    internal static string DisplayName(UiText text, EffectInstance mask, int number) =>
        mask.Options.GetValueOrDefault(O.Name) is { Length: > 0 } name ? name : Format(text, "FallbackName", number);

    internal static string Note(UiText text, EffectInstance mask, MaskShape shape, string target) =>
        Shape(text, MaskGeometry.ShapeName(shape))
        + (mask.Options.GetValueOrDefault(O.Invert) == "on" ? Get(text, "Note.Inverted") : "")
        + (MaskGeometry.IsShapeAnimated(mask) ? Get(text, "Note.Animated") : "")
        + (target.Length > 0 ? Format(text, "Note.Target", target) : "");

    internal static string Vertices(UiText text, int points, int selected) =>
        selected > 0 ? Format(text, "Vertices.Selected", points, selected) : Format(text, "Vertices", points);

    internal static string Weight(UiText text, double value) => value.ToString("0.00", text.NumberFormat);

    internal static string Count(UiText text, int count) => count switch
    {
        0 => Get(text, "Count.None"),
        1 => Get(text, "Count.One"),
        _ => Format(text, "Count.Many", count),
    };
}
