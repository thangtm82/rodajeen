using Rodaje.App.Localization;

namespace Rodaje.App.Services.Shortcuts;

/// <summary>Lo que la página muestra al elegir una tecla o un botón en el dibujo, y qué acciones se pueden poner.</summary>
public static class BindingSlots
{
    public const string NoAction = "Sin acción";

    /// <summary>Las ocho combinaciones de una tecla física con Ctrl, Mayús y Alt.</summary>
    public static IReadOnlyList<BindingSlot> ForKey(ShortcutRegistry registry, int virtualKey, Func<KeyChord, string>? keyText = null)
        => ForKey(registry, virtualKey, keyText, null);

    internal static IReadOnlyList<BindingSlot> ForKey(ShortcutRegistry registry, int virtualKey, Func<KeyChord, string>? keyText, UiText? text)
    {
        ArgumentNullException.ThrowIfNull(registry);
        keyText ??= KeyNames.Format;
        var slots = new List<BindingSlot>();
        foreach (KeyModifiers modifiers in MouseChord.ModifierLayers)
        {
            var chord = new KeyChord(virtualKey, modifiers);
            string? owner = registry.FindOwner(chord);
            string? factory = registry.Actions.FirstOrDefault(a => a.DefaultKeys(registry.Preset).Contains(chord))?.Id;
            ShortcutAction? action = owner is null ? null : registry.Find(owner);
            string? locked = ReservedKeys.Reason(chord, text);
            slots.Add(new BindingSlot(
                modifiers,
                keyText(chord),
                owner,
                action is not null ? LabelOf(registry, action.Id, text)
                    : locked is null ? text?.Get("Shortcuts.Mouse.NoAction") ?? NoAction
                    : text?.Get("Shortcuts.Binding.Editor.Reserved") ?? "Reservada",
                action?.Group,
                owner != factory,
                locked,
                ReservedKeys.Warning(chord, text)));
        }

        return slots;
    }

    /// <summary>Las ocho combinaciones de una parte del ratón en una zona.</summary>
    public static IReadOnlyList<BindingSlot> ForMouse(ShortcutRegistry registry, MouseContext context, MouseInput input) =>
        ForMouse(registry, context, input, null);

    internal static IReadOnlyList<BindingSlot> ForMouse(ShortcutRegistry registry, MouseContext context, MouseInput input, UiText? text)
    {
        ArgumentNullException.ThrowIfNull(registry);
        var slots = new List<BindingSlot>();
        foreach (KeyModifiers modifiers in MouseChord.ModifierLayers)
        {
            var chord = new MouseChord(input, modifiers);
            string chordLabel = text is null ? chord.ToString() : MouseNames.Display(chord, text);
            if (MouseGestures.Fixed(context, chord, text) is { } fixedLabel)
            {
                slots.Add(new BindingSlot(modifiers, chordLabel, null, fixedLabel, MouseGestures.Group, false, MouseGestures.FixedReason(context, chord, text), null));
                continue;
            }

            string? id = registry.Mouse.Get(context, chord);
            slots.Add(new BindingSlot(
                modifiers,
                chordLabel,
                id,
                id is null ? text?.Get("Shortcuts.Mouse.NoAction") ?? NoAction : LabelOf(registry, id, text),
                id is null ? null : GroupOf(registry, id),
                registry.Mouse.IsCustomized(context, chord),
                null,
                null));
        }

        return slots;
    }

    /// <summary>Las acciones del teclado que coinciden con la búsqueda (sin tildes ni mayúsculas).</summary>
    public static IReadOnlyList<BindingChoice> KeyChoices(ShortcutRegistry registry, string? query) =>
        KeyChoices(registry, query, null);

    internal static IReadOnlyList<BindingChoice> KeyChoices(ShortcutRegistry registry, string? query, UiText? text)
    {
        ArgumentNullException.ThrowIfNull(registry);
        return Filter(registry.Actions.Select(a => Choice(a, text)), query);
    }

    /// <summary>
    /// Lo que se puede poner en esa parte del ratón: en la rueda, sus acciones de rueda; en un botón, arrastrar (si la
    /// zona lo permite) y cualquier acción del teclado.
    /// </summary>
    public static IReadOnlyList<BindingChoice> MouseChoices(ShortcutRegistry registry, MouseContext context, MouseChord chord, string? query) =>
        MouseChoices(registry, context, chord, query, null);

    internal static IReadOnlyList<BindingChoice> MouseChoices(ShortcutRegistry registry, MouseContext context, MouseChord chord, string? query, UiText? text)
    {
        ArgumentNullException.ThrowIfNull(registry);
        IEnumerable<BindingChoice> gestures = MouseGestures.All
            .Where(g => registry.Mouse.Reason(context, chord, g.Id) is null)
            .Select(g => new BindingChoice(g.Id,
                text is null ? g.Label : MouseGestures.Label(g, text),
                text?.Get("Shortcuts.Mouse.Group") ?? MouseGestures.Group,
                text is null ? g.Description : MouseGestures.Description(g, text)));
        IEnumerable<BindingChoice> actions = chord.IsAxis
            ? []
            : registry.Actions.Select(a => Choice(a, text));
        return Filter(gestures.Concat(actions), query);
    }

    private static BindingChoice Choice(ShortcutAction action, UiText? text)
    {
        (string label, string description, string group) = text is null
            ? (action.Label, action.Description, action.Group)
            : ShortcutDisplay.Describe(action, text);
        return new BindingChoice(action.Id, label, group, description);
    }

    public static string LabelOf(ShortcutRegistry registry, string actionId) => LabelOf(registry, actionId, null);

    internal static string LabelOf(ShortcutRegistry registry, string actionId, UiText? text, bool compact = false)
    {
        if (MouseGestures.Find(actionId) is { } gesture)
        {
            return text is null ? (compact ? gesture.ShortLabel : gesture.Label)
                : compact ? MouseGestures.ShortLabel(gesture, text) : MouseGestures.Label(gesture, text);
        }

        ShortcutAction? action = registry.Find(actionId);
        if (text is null || (compact && text.Language == "es"))
        {
            return (compact ? action?.ShortLabel : action?.Label) ?? actionId;
        }

        return ShortcutDisplay.Label(actionId, action?.Label ?? actionId, text);
    }

    internal static string? CaptureRejection(ShortcutRegistry registry, MouseContext context, MouseChord chord, string actionId, UiText text) =>
        registry.Mouse.Reason(context, chord, actionId, text) is { } reason
            ? text.Format("Shortcuts.Mouse.Capture.Rejected", MouseNames.Display(chord, text), reason)
            : null;

    public static string ShortLabelOf(ShortcutRegistry registry, string actionId) =>
        MouseGestures.Find(actionId)?.ShortLabel ?? registry.Find(actionId)?.ShortLabel ?? actionId;

    public static string GroupOf(ShortcutRegistry registry, string actionId) =>
        MouseGestures.IsGesture(actionId) ? MouseGestures.Group : registry.Find(actionId)?.Group ?? MouseGestures.Group;

    private static List<BindingChoice> Filter(IEnumerable<BindingChoice> choices, string? query)
    {
        string[] words = KeyNames.Fold(query ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return [.. choices.Where(c =>
        {
            string haystack = KeyNames.Fold($"{c.Label} {c.Group} {c.Description}");
            return words.All(w => haystack.Contains(w, StringComparison.Ordinal));
        })];
    }
}
