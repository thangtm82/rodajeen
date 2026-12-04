using Rodaje.App.Localization;
using Rodaje.App.Services.Audio;
using Rodaje.App.Services.Packages;
using Rodaje.App.Services.Titles;
using Rodaje.App.Services.Tracking;
using Rodaje.Core.Editing;
using Rodaje.Core.Effects;
using Rodaje.Core.Model;
using Rodaje.Packages;
using MaskOptions = Rodaje.Core.Model.BuiltInEffects.MaskOptions;

namespace Rodaje.App.Services.Inspector;

// Las listas de los desplegables de cada panel del inspector, sin WinUI: la vista las arma aquí en cada refresco y las
// muestra con ComboBoxChoices; las pruebas arman las mismas para comprobar que elegir cualquier opción y refrescar no
// rehace el desplegable (tarea 91). Cada función devuelve la lista y la posición que se muestra elegida (−1: ninguna).

/// <summary>Los desplegables «Aplicar a…» de la pestaña «Seguimiento»: el uso y el destino.</summary>
public static class TrackingChoices
{
    /// <summary>Cada uso con su texto, en el orden del desplegable.</summary>
    public static readonly IReadOnlyList<(TrackUse Use, string Label)> Uses =
    [
        (TrackUse.FollowPosition, "Otro clip sigue la posición"),
        (TrackUse.FollowAll, "Otro clip sigue posición, escala y rotación"),
        (TrackUse.CornerPin, "Anclaje de esquinas en otro clip (pantalla, cartel)"),
        (TrackUse.Mask, "Una máscara de este clip sigue la forma"),
        (TrackUse.BlurZone, "Desenfocar la zona seguida (caras, matrículas)"),
        (TrackUse.PixelateZone, "Pixelar la zona seguida"),
        (TrackUse.Stabilize, "Estabilizar este clip en lo seguido"),
    ];

    /// <summary>Los usos que admite un seguimiento de <paramref name="kind"/>; se elige <paramref name="chosen"/> si sigue, o el primero.</summary>
    public static (ChoiceList<TrackUse> List, int Selected) ForKind(PointTrackKind kind, TrackUse? chosen) =>
        ForKind(UiText.Current, kind, chosen);

    internal static (ChoiceList<TrackUse> List, int Selected) ForKind(UiText text, PointTrackKind kind, TrackUse? chosen)
    {
        var uses = new ChoiceList<TrackUse>();
        foreach ((TrackUse use, _) in Uses)
        {
            if (TrackApply.Supports(kind, use))
            {
                uses.Add(TrackingText.Get(text, "Use." + use), use);
            }
        }

        return (uses, chosen is { } c && uses.IndexOf(c) is >= 0 and var index ? index : 0);
    }

    /// <summary>
    /// A qué se aplica <paramref name="use"/> en <paramref name="clip"/>: los clips de video que se le solapan (para seguir o
    /// anclar; con un texto de ayuda si no hay ninguno), sus máscaras (con «Una máscara nueva») o nada. Se elige
    /// <paramref name="chosen"/> si sigue, o el primero.
    /// </summary>
    public static (ChoiceList<string?> List, int Selected) Targets(Project project, Sequence sequence, Clip clip, TrackUse use, string? chosen) =>
        Targets(UiText.Current, project, sequence, clip, use, chosen);

    internal static (ChoiceList<string?> List, int Selected) Targets(UiText text, Project project, Sequence sequence, Clip clip, TrackUse use, string? chosen)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        ArgumentNullException.ThrowIfNull(clip);
        var targets = new ChoiceList<string?>();
        if (use is TrackUse.FollowPosition or TrackUse.FollowAll or TrackUse.CornerPin)
        {
            foreach (Track track in sequence.VideoTracks)
            {
                foreach (Clip other in track.Clips)
                {
                    if (other.Id != clip.Id && other.Start < clip.End && other.End > clip.Start
                        && (use != TrackUse.CornerPin || (other.Generator is null && !other.IsCompound)))
                    {
                        targets.Add(TrackingText.Format(text, "Target.Clip", ClipLabels.Name(project, other, "Clip"), track.Name), other.Id);
                    }
                }
            }

            if (targets.Count == 0)
            {
                targets.Add(use == TrackUse.CornerPin ? TrackingText.Get(text, "Target.NeedVideo") : TrackingText.Get(text, "Target.NeedOverlay"), null);
            }
        }
        else if (use == TrackUse.Mask)
        {
            targets.Add(TrackingText.Get(text, "Target.NewMask"), null);
            int number = 0;
            foreach (EffectInstance mask in clip.Effects.Where(e => e.Type == BuiltInEffects.Mask))
            {
                number++;
                targets.Add(MaskText.DisplayName(text, mask, number), mask.Id);
            }
        }

        return (targets, targets.Count == 0 ? -1 : Math.Max(0, targets.IndexOf(chosen)));
    }
}

/// <summary>El desplegable de estilos de la pestaña «Texto».</summary>
public static class TextStyleChoices
{
    /// <summary>Los estilos de texto que se ofrecen (los de fábrica por su nombre; los de paquetes, con su origen).</summary>
    public static ChoiceList<LibraryElement> Build(PackageScan scan) => Build(scan, null);

    internal static ChoiceList<LibraryElement> Build(PackageScan scan, Func<LibraryElement, string>? label)
    {
        ArgumentNullException.ThrowIfNull(scan);
        var styles = new ChoiceList<LibraryElement>();
        foreach (LibraryElement element in LibraryElements.For(LibraryCategory.Text, scan))
        {
            string name = label?.Invoke(element) ?? element.Name;
            styles.Add(element.IsBuiltIn ? name : $"{name} · {element.Source}", element);
        }

        return styles;
    }

    /// <summary>
    /// El estilo de <paramref name="styles"/> que tiene el título: el de su origen (primero por el id actual y, si ninguno lo
    /// tiene, por el antiguo) o, sin origen, el de fábrica si no se cambió; −1 si ninguno.
    /// </summary>
    public static int IndexOf(ChoiceList<LibraryElement> styles, TextStyle style)
    {
        ArgumentNullException.ThrowIfNull(styles);
        ArgumentNullException.ThrowIfNull(style);
        if (style.Source is { } source)
        {
            // El id exacto gana: un estilo anterior en la lista puede tener como id antiguo el id actual de otro.
            int exact = Find(styles, e => e.Reference == source);
            return exact >= 0 ? exact : Find(styles, e => e.LegacyReference == source);
        }

        return Find(styles, e => e.IsBuiltIn && BuiltInStyles.Find(e.Reference) is { } builtIn && style.ContentEquals(builtIn));
    }

    private static int Find(ChoiceList<LibraryElement> styles, Func<LibraryElement, bool> match)
    {
        for (int i = 0; i < styles.Count; i++)
        {
            if (match(styles.Values[i]))
            {
                return i;
            }
        }

        return -1;
    }
}

/// <summary>El desplegable de destino de la pestaña «Máscaras».</summary>
public static class MaskTargetChoices
{
    /// <summary>
    /// El valor de «Zona de los efectos con “Dónde”» (el uso «limitar efectos» de color y filtros, no un efecto). Empieza con
    /// U+0001 para que no coincida nunca con el id de un efecto.
    /// </summary>
    public const string EffectsZone = "\u0001zona";

    /// <summary>
    /// La capa (vacío), la zona de los efectos, cada efecto de <paramref name="clip"/> que admite máscara y, si el destino
    /// guardado ya no está, «Un efecto que ya no está»; se elige el destino de <paramref name="mask"/>.
    /// </summary>
    public static (ChoiceList<string> List, int Selected) Build(Clip clip, EffectInstance mask) =>
        Build(UiText.Current, clip, mask);

    internal static (ChoiceList<string> List, int Selected) Build(UiText text, Clip clip, EffectInstance mask)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(mask);
        var targets = new ChoiceList<string>();
        targets.Add(MaskText.Get(text, "Target.Layer"), "");
        targets.Add(MaskText.Get(text, "Target.Zone"), EffectsZone);
        foreach (EffectInstance effect in clip.Effects)
        {
            if (MaskEdits.CanBeMasked(effect.Type))
            {
                targets.Add(MaskText.Format(text, effect.Enabled ? "Target.Effect" : "Target.Disabled",
                    EffectUi.Name(text, effect.Type)), effect.Id);
            }
        }

        string current = mask.Options.GetValueOrDefault(MaskOptions.Target) is { Length: > 0 } target ? target
            : mask.Options.GetValueOrDefault(MaskOptions.Use) == "effects" ? EffectsZone : "";
        if (!targets.Contains(current))
        {
            targets.Add(MaskText.Get(text, "Target.Missing"), current);
        }

        return (targets, targets.IndexOf(current));
    }
}
