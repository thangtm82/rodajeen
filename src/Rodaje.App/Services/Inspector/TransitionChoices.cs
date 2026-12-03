using Rodaje.App.Localization;
using Rodaje.Core.Effects;
using Rodaje.Core.Model;
using Rodaje.Packages;

namespace Rodaje.App.Services.Inspector;

/// <summary>El desplegable de tipo de la pestaña «Transición».</summary>
public static class TransitionChoices
{
    /// <summary>
    /// Los tipos de la pista (<see cref="TransitionEditor.TypesFor"/>) y, fuera de las de audio, las transiciones de los
    /// paquetes instalados; el tipo actual se elige y, si no está (un tipo de imagen en una pista de audio, de antes del
    /// formato 12, o un paquete que falta), se añade al final.
    /// </summary>
    public static (ChoiceList<(string Type, string Preset)> List, int Selected) Types(TrackKind kind, PackageScan installed, string type, string preset)
        => Types(kind, installed, type, preset, UiText.Current);

    internal static (ChoiceList<(string Type, string Preset)> List, int Selected) Types(
        TrackKind kind, PackageScan installed, string type, string preset, UiText text)
    {
        ArgumentNullException.ThrowIfNull(installed);
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(preset);
        var types = new ChoiceList<(string Type, string Preset)>();
        foreach (EffectDefinition definition in TransitionEditor.TypesFor(kind))
        {
            types.Add(EffectUi.Name(text, definition.Type), (definition.Type, ""));
        }

        if (kind != TrackKind.Audio)
        {
            foreach (PackageItemEntry entry in installed.Items(ItemKind.Transition))
            {
                string source = entry.Package.Origin == PackageOrigin.Own ? TransitionText.Get(text, "Own") : entry.Package.Manifest.Name;
                types.Add($"{entry.Item.Name} · {source}", (BuiltInTransitions.Preset, entry.Reference.ToString()));
            }
        }

        // Una transición propia guardada con su id de la v1.0.0 se elige por el actual.
        int index = types.IndexOf((type, preset.Length > 0 ? installed.Canonical(preset, ItemKind.Transition) : preset));
        if (index < 0)
        {
            types.Add(preset.Length > 0 ? TransitionText.Format(text, "MissingChoice", preset) : EffectUi.Name(text, type), (type, preset));
            index = types.Count - 1;
        }

        return (types, index);
    }
}
