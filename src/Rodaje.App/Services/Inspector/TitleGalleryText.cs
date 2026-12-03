using Rodaje.App.Localization;
using Rodaje.Core.Model;
using Rodaje.Core.Text;

namespace Rodaje.App.Services.Inspector;

internal static class TitleGalleryText
{
    internal static string Preset(UiText text, TextAnimationPreset preset, bool help = false) =>
        text.GetOr("Inspector.Text.Pro.Preset." + preset.Id + (help ? ".Help" : ".Name"), help ? preset.Description : preset.Name);

    internal static string Style(UiText text, bool builtIn, string reference, string name) =>
        builtIn ? text.GetOr("Inspector.Text.Pro.BuiltIn." + reference, name) : name;

    internal static string Describe(UiText text, StyleAnimation? animation, bool entry)
    {
        if (animation is null)
        {
            return text.Get(entry ? "Inspector.Text.Pro.Entry.None" : "Inspector.Text.Pro.Exit.None");
        }

        TextAnimationPreset? preset = TextAnimationPresets.Match(animation, entry);
        string name = preset is null ? text.Get("Inspector.Text.Pro.Animation.Custom") : Preset(text, preset);
        string unit = text.GetOr("Inspector.Text.Pro.UnitSuffix." + animation.Unit, "");
        return text.Format(entry ? "Inspector.Text.Pro.Entry.Summary" : "Inspector.Text.Pro.Exit.Summary", name, unit);
    }
}
