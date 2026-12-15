using System.Text.Json;
using System.Buffers;
using System.Text;
using Rodaje.App.Services.Effects;
using Rodaje.Core.Commands;
using Rodaje.Core.Editing;
using Rodaje.Core.Effects;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;

namespace Rodaje.App.Services.Inspector;

/// <summary>Allow-list of AI tools backed by the editor's real effect definitions.</summary>
internal static class AiToolRegistry
{
    private static readonly string[] EditableEffects =
    [
        BuiltInEffects.Transform,
        BuiltInEffects.Color,
        BuiltInEffects.Vignette,
        BuiltInEffects.Blur,
    ];

    private const int MaxCalls = 24;
    private const string ToolName = "set_video_effect_parameter";

    internal sealed record ToolCall(string Effect, string Parameter, double Value);

    internal static string ModelInstructions()
    {
        string example = BuildToolCallExampleJson();
        const string template = """
            You are a video-edit planning assistant. Return only JSON matching this example:
            __EXAMPLE__
            Each call sets one numeric parameter on the selected video clip. Multiple calls are allowed.
            Only use the registered effects and parameters listed here:
            __EFFECTS__
            Values use native Rodaje project units: scale and opacity are fractions (1.0 = 100%),
            rotation is clockwise degrees, exposure is EV, blur radius is pixels; all other values use
            their native model units. Convert the user's request to absolute values.
            If any requested edit is unsupported, ambiguous, relative without a known baseline, or out of range,
            return an object with an empty tool_calls array. Do not add explanations or extra JSON properties.
            """;
        return template.Replace("__EXAMPLE__", example, StringComparison.Ordinal)
            .Replace("__EFFECTS__", BuildEffectCatalogJson(), StringComparison.Ordinal);
    }

    private static string BuildToolCallExampleJson()
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteStartArray("tool_calls");
            writer.WriteStartObject();
            writer.WriteString("name", ToolName);
            writer.WriteStartObject("arguments");
            writer.WriteString("effect", "registered-effect-id");
            writer.WriteString("parameter", "registered-parameter-id");
            writer.WriteNumber("value", 0);
            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static string BuildEffectCatalogJson()
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartArray();
            foreach (string type in EditableEffects)
            {
                EffectDefinition definition = EffectRegistry.Find(type)!;
                writer.WriteStartObject();
                writer.WriteString("effect", type);
                writer.WriteStartArray("parameters");
                foreach (ParameterDefinition parameter in definition.Parameters.Where(p => p.Animatable))
                {
                    writer.WriteStartObject();
                    writer.WriteString("name", parameter.Name);
                    writer.WriteNumber("minimum", parameter.Minimum);
                    writer.WriteNumber("maximum", parameter.Maximum);
                    writer.WriteNumber("default", parameter.DefaultValue);
                    writer.WriteEndObject();
                }
                writer.WriteEndArray();
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    internal static IReadOnlyList<ToolCall> Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || root.EnumerateObject().Count() != 1 ||
            !root.TryGetProperty("tool_calls", out JsonElement calls) || calls.ValueKind != JsonValueKind.Array ||
            calls.GetArrayLength() is < 1 or > MaxCalls)
            throw new JsonException("Invalid AI tool call envelope.");

        List<ToolCall> parsed = [];
        HashSet<string> unique = new(StringComparer.Ordinal);
        foreach (JsonElement call in calls.EnumerateArray())
        {
            if (call.ValueKind != JsonValueKind.Object || call.EnumerateObject().Count() != 2 ||
                !call.TryGetProperty("name", out JsonElement name) || name.ValueKind != JsonValueKind.String ||
                name.GetString() != ToolName ||
                !call.TryGetProperty("arguments", out JsonElement args) || args.ValueKind != JsonValueKind.Object ||
                args.EnumerateObject().Count() != 3 ||
                !args.TryGetProperty("effect", out JsonElement effectJson) || effectJson.ValueKind != JsonValueKind.String ||
                !args.TryGetProperty("parameter", out JsonElement parameterJson) || parameterJson.ValueKind != JsonValueKind.String ||
                !args.TryGetProperty("value", out JsonElement number) || number.ValueKind != JsonValueKind.Number ||
                !number.TryGetDouble(out double value) || !double.IsFinite(value))
                throw new JsonException("Malformed AI tool call.");

            string effect = effectJson.GetString()!;
            string parameter = parameterJson.GetString()!;
            if (!EditableEffects.Contains(effect, StringComparer.Ordinal) || !unique.Add(effect + "\n" + parameter))
                throw new JsonException("Unknown or duplicate AI tool call.");

            ParameterDefinition? definition = EffectRegistry.Find(effect)?.FindParameter(parameter);
            if (definition is null || !definition.Animatable || value < definition.Minimum || value > definition.Maximum)
                throw new JsonException("AI tool argument is outside the registered contract.");

            parsed.Add(new ToolCall(effect, parameter, value));
        }
        return parsed;
    }

    internal static string Describe(IReadOnlyList<ToolCall> calls, bool spanish) =>
        string.Join(Environment.NewLine, calls.Select(c =>
            $"{c.Effect} · {c.Parameter}: {c.Value.ToString("G", System.Globalization.CultureInfo.InvariantCulture)}"));

    internal static SequenceEditCommand CreateCommand(IReadOnlyList<ToolCall> calls, string sequenceId, string clipId, Time position)
    {
        ArgumentNullException.ThrowIfNull(calls);
        if (calls.Count is < 1 or > MaxCalls) throw new ArgumentOutOfRangeException(nameof(calls));
        ToolCall[] snapshot = [.. calls];
        return new SequenceEditCommand("AiEditor", sequenceId, ctx =>
        {
            List<string> created = [];
            foreach (ToolCall call in snapshot)
            {
                if (EffectEdits.EnsureEffect(ctx, clipId, call.Effect) is { } id) created.Add(id);
                Clip clip = ctx.Sequence.GetClip(clipId).Clip;
                EffectInstance effect = clip.Effects.Find(e => e.Type == call.Effect && e.Enabled)
                    ?? clip.Effects.Find(e => e.Type == call.Effect)
                    ?? throw new EditException($"Missing effect {call.Effect}.");
                EffectEdits.SetParameter(ctx, clipId, effect.Id, call.Parameter, call.Value,
                    EffectCommands.KeyframeTime(clip, position));
            }
            return created;
        });
    }
}
