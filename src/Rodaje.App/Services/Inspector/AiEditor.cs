using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Rodaje.Core.Commands;
using Rodaje.Core.Timing;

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
            ["options"] = new JsonObject { ["temperature"] = 0, ["num_predict"] = 512 },
            ["system"] = AiToolRegistry.ModelInstructions(),
            ["prompt"] = prompt,
        };
        using var body = new StringContent(request.ToJsonString(), Encoding.UTF8, "application/json");
        using var response = await Client.PostAsync(new Uri("http://127.0.0.1:11434/api/generate"), body, cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
        JsonElement root = result.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("done", out JsonElement done) ||
            done.ValueKind != JsonValueKind.True || !root.TryGetProperty("response", out JsonElement answer) ||
            answer.ValueKind != JsonValueKind.String)
            throw new JsonException();
        return Plan.Parse(answer.GetString()!);
    }

    internal sealed class Plan
    {
        private readonly IReadOnlyList<AiToolRegistry.ToolCall> _calls;
        private Plan(IReadOnlyList<AiToolRegistry.ToolCall> calls) => _calls = calls;
        internal static Plan Parse(string json) => new(AiToolRegistry.Parse(json));
        internal string Describe(bool spanish) => AiToolRegistry.Describe(_calls, spanish);
        internal SequenceEditCommand Command(string sequenceId, string clipId, Time position) =>
            AiToolRegistry.CreateCommand(_calls, sequenceId, clipId, position);
    }
}
