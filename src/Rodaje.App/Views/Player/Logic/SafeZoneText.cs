using System.Globalization;
using Rodaje.App.Localization;
using Rodaje.App.Services.Format;
using Rodaje.App.Services.SafeZones;

namespace Rodaje.App.Views.Player;

internal readonly struct SafeZoneText(UiText locale)
{
    internal string Get(string key) => locale.Get("Viewer.SafeZones." + key);

    internal string Format(string key, params object[] values) => locale.Format("Viewer.SafeZones." + key, values);

    internal string Name(SafeZoneChoice choice) => choice.Origin == SafeZoneOrigin.BuiltIn
        ? locale.GetOr("Viewer.SafeZones.Factory." + choice.Preset.Id, choice.Name) : choice.Name;

    internal string ZoneLabel(SafeZoneChoice choice, int index) => choice.Origin == SafeZoneOrigin.BuiltIn
        ? locale.GetOr("Viewer.SafeZones.Factory." + choice.Preset.Id + "." + index.ToString(CultureInfo.InvariantCulture), choice.Preset.Zones[index].Label)
        : choice.Preset.Zones[index].Label;

    internal string MenuLabel(SafeZoneChoice choice)
    {
        string name = Name(choice);
        string label = choice.Origin == SafeZoneOrigin.Own ? Format("Own", name) : name;
        string aspect = choice.Preset.AspectText;
        return aspect.Length > 0 && !label.Contains(aspect, StringComparison.Ordinal) ? Format("WithAspect", label, aspect) : label;
    }

    internal string? AspectTip(SafeZoneChoice choice, int width, int height) => choice.Preset.Fits(width, height) ? null
        : Format("AspectMismatch", choice.Preset.AspectText, ProjectFormatText.Aspect(locale, width, height));

    internal string EditorName(SafeZoneChoice? own, SafeZoneChoice? from) => own?.Name
        ?? (from is { Origin: not SafeZoneOrigin.Own } ? Format("CopyName", Name(from)) : Get("MyZones"));

    internal static string SavedName(string entered, string suggestion, string canonical) =>
        string.Equals(entered, suggestion, StringComparison.Ordinal) ? canonical : entered;
}
