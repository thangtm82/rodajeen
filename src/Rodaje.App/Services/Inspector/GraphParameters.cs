using Rodaje.App.Localization;
using Rodaje.Core.Effects;
using Rodaje.Core.Model;

namespace Rodaje.App.Services.Inspector;

public sealed record GraphParameter(string ClipId, string EffectId, ParameterSpec Spec, string Label);

/// <summary>Catálogo de parámetros animables presentes, incluidos audio, máscaras, instancias repetidas y la curva de velocidad.</summary>
public static class GraphParameters
{
    public static IReadOnlyList<GraphParameter> For(Clip clip, ParameterSpec.Context context) => For(clip, context, null);

    internal static IReadOnlyList<GraphParameter> For(Clip clip, ParameterSpec.Context context, UiText? text)
    {
        ArgumentNullException.ThrowIfNull(clip);
        var result = new List<GraphParameter>();
        for (int i = 0; i < clip.Effects.Count; i++)
        {
            EffectInstance effect = clip.Effects[i];
            foreach ((string name, Parameter parameter) in effect.Parameters)
            {
                ParameterDefinition? definition = EffectRegistry.Find(effect.Type)?.FindParameter(name);
                if (definition is not { Animatable: true })
                {
                    continue;
                }

                ParameterSpec spec = EffectUi.Find(effect.Type, name) is not null
                    ? ParameterSpec.For(effect.Type, name, context)
                    : new ParameterSpec(effect.Type, name, name, "Cambiar " + name, definition.Minimum, definition.Maximum,
                        0.01, 1, parameter.Value, 3, "", true)
                    { ModelMinimum = definition.Minimum, ModelMaximum = definition.Maximum };
                string effectName = EffectUi.Name(effect.Type);
                string parameterName = spec.Label;
                if (text is not null)
                {
                    effectName = text.GetOr("Inspector.Effect." + effect.Type + ".Name", effectName);
                    parameterName = InspectorParameterText.Label(text, spec);
                }

                result.Add(new GraphParameter(clip.Id, effect.Id, spec, $"{i + 1}. {effectName} · {parameterName}"));
            }
        }

        if (SpeedGraph.Has(clip))
        {
            result.Add(new GraphParameter(clip.Id, SpeedGraph.EffectId, SpeedGraph.Spec, text?.Get("Inspector.Graph.ClipSpeed") ?? "Velocidad del clip"));
        }

        return result;
    }

    /// <summary>El clip y el efecto que dibuja la gráfica para una opción del catálogo; para la velocidad, los sintéticos de <see cref="SpeedGraph"/>.</summary>
    public static (Clip? Clip, EffectInstance? Effect) Resolve(Clip? clip, string? effectId)
    {
        if (clip is null)
        {
            return (null, null);
        }

        if (effectId == SpeedGraph.EffectId)
        {
            return SpeedGraph.View(clip) is { } view ? view : (null, null);
        }

        return (clip, clip.Effects.FirstOrDefault(e => e.Id == effectId));
    }
}
