using Rodaje.App.Localization;
using Rodaje.App.Services.Effects;
using Rodaje.Packages;

namespace Rodaje.App.Services.Inspector;

/// <summary>El desplegable de LUT de la pestaña «Filtros» (corrección de color).</summary>
public static class LutChoices
{
    /// <summary>
    /// «Sin LUT» (vacío), las LUT de los paquetes instalados, la actual si no es de ellas (un archivo o un paquete que
    /// falta) y «Cargar .cube…» (nulo); se elige la actual.
    /// </summary>
    public static (ChoiceList<string?> List, int Selected) Build(PackageScan installed, string current) =>
        Build(UiText.Current, installed, current);

    internal static (ChoiceList<string?> List, int Selected) Build(UiText text, PackageScan installed, string current)
    {
        ArgumentNullException.ThrowIfNull(installed);
        ArgumentNullException.ThrowIfNull(current);
        // Una LUT propia guardada con su id de la v1.0.0 se elige por el actual.
        current = installed.Canonical(current, ItemKind.Lut);
        var luts = new ChoiceList<string?>();
        luts.Add(text.Get("Inspector.Filters.Lut.None"), "");
        foreach (PackageItemEntry entry in installed.Items(ItemKind.Lut))
        {
            luts.Add($"{entry.Item.Name} · {entry.Package.Manifest.Name}", entry.Reference.ToString());
        }

        if (current.Length > 0 && !luts.Contains(current))
        {
            string name = LutReference.DisplayName(current, installed);
            string label = LutReference.IsFile(current) ? "Inspector.Filters.Lut.File" : "Inspector.Filters.Lut.Missing";
            luts.Add(text.Format(label, name), current);
        }

        luts.Add(text.Get("Inspector.Filters.Lut.Load"), null);
        return (luts, luts.IndexOf(current));
    }
}
