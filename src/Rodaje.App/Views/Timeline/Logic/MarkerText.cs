using Rodaje.App.Localization;

namespace Rodaje.App.Views.Timeline.Logic;

internal static class MarkerText
{
    internal static string Name(string storedName, UiText text) =>
        storedName.Length == 0 ? text.Get("Markers.Unnamed") : storedName;

    internal static string Tip(string? note, UiText text)
    {
        string help = text.Get("Markers.GoThereHelp");
        return note is null ? help : text.Format("Markers.GoThereWithNote", note, help);
    }

    internal static string Summary(int markers, int regions, UiText text)
    {
        string markerCount = text.Format(markers == 1 ? "Markers.Count.Markers.One" : "Markers.Count.Markers.Many", markers);
        string regionCount = text.Format(regions == 1 ? "Markers.Count.Regions.One" : "Markers.Count.Regions.Many", regions);
        return text.Format("Markers.Summary", markerCount, regionCount);
    }
}
