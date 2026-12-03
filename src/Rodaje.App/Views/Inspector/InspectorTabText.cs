using Rodaje.App.Localization;

namespace Rodaje.App.Views.Inspector;

internal static class InspectorTabText
{
    internal static string Display(UiText text, string tab) => text.Get("Shell.Menu.Action.inspector:" + tab);

    // Existing workspace JSON stores these names. Never persist localized labels.
    internal static string WorkspaceName(string? tab) => tab switch
    {
        "Properties" => "Propiedades",
        "Text" => "Texto",
        "Speed" => "Velocidad",
        "Filters" => "Filtros",
        "Masks" => "Máscaras",
        "Graph" => "Gráfica",
        "Tracking" => "Seguimiento",
        "Dynamics" => "Dinámica",
        "Transition" => "Transición",
        _ => string.Empty,
    };

    internal static string Jobs(UiText text, int active) =>
        active > 0 ? text.Format("Inspector.Jobs.Count", active) : Display(text, "Jobs");
}
