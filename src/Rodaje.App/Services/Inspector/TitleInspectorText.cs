using Rodaje.App.Localization;
using Rodaje.Core.Model;

namespace Rodaje.App.Services.Inspector;

// View-only projection. Text, font families, style names, and animation curve keys are never changed.
internal static class TitleInspectorText
{
    internal static string Animation(UiText text, StyleAnimation? animation, bool entry)
    {
        if (animation is null)
        {
            return text.Get(entry ? "Inspector.Text.NoEntry" : "Inspector.Text.NoExit");
        }

        var parts = new List<string>();
        foreach (string key in animation.Curves.Keys)
        {
            string? kind = key switch
            {
                "x" or "y" => "Position",
                "scale" => "Scale",
                "rotation" => "Rotation",
                "opacity" => "Opacity",
                StyleAnimation.Blur => "Blur",
                _ => null,
            };
            string part = kind is null ? key : text.Get("Inspector.Text.Curve." + kind);
            if (!parts.Contains(part))
            {
                parts.Add(part);
            }
        }

        string seconds = animation.DurationSeconds.ToString("0.##", text.NumberFormat);
        string detail = text.Format(entry ? "Inspector.Text.EntryTime" : "Inspector.Text.ExitTime", seconds);
        return parts.Count == 0 ? detail : detail + " · " + string.Join(", ", parts);
    }

    internal static string StyleName(UiText text, string? name) =>
        !string.IsNullOrEmpty(name) ? text.Format("Inspector.Text.Style.Edited", name) : text.Get("Inspector.Text.Style.Custom");

    internal static string FontFallback(UiText text, string family, string packageId, string? fallback) =>
        text.Format("Inspector.Text.Font.MissingPackage", family, packageId, fallback ?? text.Get("Inspector.Text.Font.System"));
}
