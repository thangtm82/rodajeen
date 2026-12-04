using Rodaje.App.Localization;
using Rodaje.App.Services.Audio;
using Rodaje.App.Services.Titles;
using Rodaje.Core.Model;

namespace Rodaje.App.Services.Inspector;

/// <summary>Los desplegables de la pestaña «Dinámica»: a qué se aplica, el preajuste y el sidechain.</summary>
public static class DynamicsChoices
{
    /// <summary>
    /// Lo que hay para elegir (el clip de audio <paramref name="clip"/>, si hay, cada pista de audio, cada bus y la mezcla) y
    /// el dueño que se muestra: <paramref name="chosen"/> si sigue en la lista; si no, la mezcla sin clip o el primero.
    /// </summary>
    public static (ChoiceList<DynamicsOwner> List, DynamicsOwner Chosen) Targets(Project project, Sequence sequence, string? clip, DynamicsOwner? chosen)
        => Targets(project, sequence, clip, chosen, UiText.Current);

    internal static (ChoiceList<DynamicsOwner> List, DynamicsOwner Chosen) Targets(Project project, Sequence sequence, string? clip, DynamicsOwner? chosen, UiText text)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(sequence);
        var owners = new List<DynamicsOwner>();
        if (clip is not null)
        {
            owners.Add(new DynamicsOwner(DynamicsOwnerKind.Clip, clip));
        }

        owners.AddRange(sequence.AudioTracks.Select(t => new DynamicsOwner(DynamicsOwnerKind.Track, t.Id)));
        owners.AddRange(sequence.AudioBuses.Select(b => new DynamicsOwner(DynamicsOwnerKind.Bus, b.Id)));
        owners.Add(DynamicsOwner.Mix(sequence));
        if (chosen is null || !owners.Contains(chosen))
        {
            chosen = owners.Count > 1 && clip is null ? DynamicsOwner.Mix(sequence) : owners[0];
        }

        var targets = new ChoiceList<DynamicsOwner>();
        foreach (DynamicsOwner owner in owners)
        {
            targets.Add(TargetName(project, sequence, owner, text), owner);
        }

        return (targets, chosen);
    }

    /// <summary>El texto de cada dueño en el desplegable de destino.</summary>
    public static string TargetName(Project project, Sequence sequence, DynamicsOwner owner)
        => TargetName(project, sequence, owner, UiText.Current);

    internal static string TargetName(Project project, Sequence sequence, DynamicsOwner owner, UiText text)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        ArgumentNullException.ThrowIfNull(owner);
        return owner.Kind switch
        {
            DynamicsOwnerKind.Clip => DynamicsText.Format(text, "Target.Clip", ClipLabels.Name(project, sequence.GetClip(owner.Id).Clip, DynamicsText.Get(text, "Target.AudioFallback"))),
            DynamicsOwnerKind.Track => DynamicsText.Format(text, "Target.Track", sequence.GetTrack(owner.Id).Name),
            DynamicsOwnerKind.Bus => DynamicsText.Format(text, "Target.Bus", sequence.FindBus(owner.Id)?.Name ?? ""),
            _ => DynamicsText.Get(text, "Target.Mix"),
        };
    }

    /// <summary>
    /// Los preajustes: el valor de cada elemento es −1 «Sin compresor», el índice en <see cref="AudioPresets.All"/> o −2
    /// «Personalizado»; se elige «Sin compresor» si no hay compresor, el preajuste que coincide o «Personalizado».
    /// </summary>
    public static (ChoiceList<int> List, int Selected) Presets(bool hasCompressor, AudioPreset? matching)
        => Presets(hasCompressor, matching, UiText.Current);

    internal static (ChoiceList<int> List, int Selected) Presets(bool hasCompressor, AudioPreset? matching, UiText text)
    {
        var presets = new ChoiceList<int>();
        presets.Add(DynamicsText.Get(text, "Preset.None"), -1);
        for (int i = 0; i < AudioPresets.All.Count; i++)
        {
            presets.Add(AudioPresetText.Name(AudioPresets.All[i], text), i);
        }

        presets.Add(DynamicsText.Get(text, "Preset.Custom"), -2);
        int selected = !hasCompressor ? 0 : matching is null ? presets.Count - 1 : 1 + AudioPresets.All.ToList().IndexOf(matching);
        return (presets, selected);
    }

    /// <summary>
    /// El sidechain: «Su propio audio» (nulo), cada pista candidata por su id y, si el sidechain guardado ya no es una de
    /// ellas, «Una pista que ya no está»; se elige el guardado o, si no hay, «Su propio audio».
    /// </summary>
    public static (ChoiceList<string?> List, int Selected) Sidechains(IEnumerable<Track> candidates, string? key)
        => Sidechains(candidates, key, UiText.Current);

    internal static (ChoiceList<string?> List, int Selected) Sidechains(IEnumerable<Track> candidates, string? key, UiText text)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        var sidechains = new ChoiceList<string?>();
        sidechains.Add(DynamicsText.Get(text, "Sidechain.Own"), null);
        foreach (Track track in candidates)
        {
            sidechains.Add(DynamicsText.Format(text, "Target.Track", track.Name), track.Id);
        }

        if (!string.IsNullOrEmpty(key) && !sidechains.Contains(key))
        {
            sidechains.Add(DynamicsText.Get(text, "Sidechain.Missing"), key);
        }

        return (sidechains, Math.Max(0, sidechains.IndexOf(string.IsNullOrEmpty(key) ? null : key)));
    }
}
