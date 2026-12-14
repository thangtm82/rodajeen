using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Rodaje.App.Services.Effects;
using Rodaje.Core.Commands;
using Rodaje.Core.Editing;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;
using T = Rodaje.Core.Model.BuiltInEffects.TransformParameters;

namespace Rodaje.App.Services.Inspector;

internal static class AiEditor
{
    private static readonly HttpClient Client = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        UseCookies = false,
    })
    {
        Timeout = TimeSpan.FromSeconds(90),
        MaxResponseContentBufferSize = 65536,
    };

    internal static async Task<Plan> GenerateAsync(string prompt, CancellationToken cancellationToken)
    {
        var request = new JsonObject
        {
            ["model"] = "qwen2.5:3b",
            ["stream"] = false,
            ["format"] = "json",
            ["options"] = new JsonObject { ["temperature"] = 0, ["num_predict"] = 128 },
            ["system"] = """
                Translate the user's video edit into one flat JSON object of absolute numeric settings.
                Allowed keys: scale (percent 1..400), rotation (clockwise degrees -360..360),
                opacity (percent 0..100). Include only explicitly requested settings.
                If any part is unsupported, ambiguous or relative, return {}. No explanations.
                """,
            ["prompt"] = prompt,
        };
        using var body = new StringContent(request.ToJsonString(), Encoding.UTF8, "application/json");
        using var response = await Client.PostAsync(new Uri("http://127.0.0.1:11434/api/generate"), body, cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
        var root = result.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("done", out var done)
            || done.ValueKind != JsonValueKind.True || !root.TryGetProperty("response", out var answer)
            || answer.ValueKind != JsonValueKind.String)
        {
            throw new JsonException();
        }

        return Plan.Parse(answer.GetString()!);
    }

    internal sealed class Plan
    {
        private readonly Dictionary<string, double> _values = new(StringComparer.Ordinal);

        private Plan() { }

        internal static Plan Parse(string json)
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new JsonException();
            }

            var plan = new Plan();
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind != JsonValueKind.Number || !property.Value.TryGetDouble(out double value)
                    || !plan._values.TryAdd(property.Name, value))
                {
                    throw new JsonException();
                }

                bool valid = property.Name switch
                {
                    T.Scale => value is >= 1 and <= 400,
                    T.Rotation => value is >= -360 and <= 360,
                    T.Opacity => value is >= 0 and <= 100,
                    _ => false,
                };
                if (!valid)
                {
                    throw new JsonException();
                }
            }

            return plan._values.Count > 0 ? plan : throw new JsonException();
        }

        internal string Describe(bool spanish) => string.Join(Environment.NewLine, _values.Select(pair =>
            pair.Key switch
            {
                T.Scale => $"{(spanish ? "Escala" : "Scale")}  {pair.Value}%",
                T.Rotation => $"{(spanish ? "Rotación" : "Rotation")}  {pair.Value}°",
                _ => $"{(spanish ? "Opacidad" : "Opacity")}  {pair.Value}%",
            }));

        internal SequenceEditCommand Command(string sequenceId, string clipId, Time position) =>
            new("AiEditor", sequenceId, ctx =>
            {
                string? created = EffectEdits.EnsureEffect(ctx, clipId, BuiltInEffects.Transform);
                var clip = ctx.Sequence.GetClip(clipId).Clip;
                var effect = ClipPropertyEditor.FindEffect(clip, BuiltInEffects.Transform)!;
                Time at = EffectCommands.KeyframeTime(clip, position);
                foreach (var (name, value) in _values)
                {
                    EffectEdits.SetParameter(ctx, clipId, effect.Id, name, name == T.Rotation ? value : value / 100, at);
                }

                return created is null ? Array.Empty<string>() : new[] { created };
            });
    }
}
