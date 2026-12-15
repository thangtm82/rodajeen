using System.Text.Json;
using System.Text.Json.Nodes;
using Rodaje.App.Services.Modules;
using Rodaje.Core.Commands;
using Rodaje.Core.Timing;

namespace Rodaje.App.Services.Inspector;

internal static class AiEditor
{
    internal const string ModuleId = "modulo-ai-editor";
    internal const string Function = "plan-edits";
    internal const string DefaultModel = "qwen2.5:3b";

    internal static bool ValidModel(string? model) => !string.IsNullOrWhiteSpace(model) &&
        model.Length <= 128 && model.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' or ':' or '/');

    internal static async Task<Plan> GenerateAsync(ModuleManager modules, string model, string prompt, CancellationToken cancellationToken)
    {
        using var request = JsonDocument.Parse(new JsonObject
        {
            ["model"] = model, ["prompt"] = prompt, ["system"] = AiToolRegistry.ModelInstructions(),
        }.ToJsonString());
        var result = await modules.InvokeAsync(ModuleId, Function, request.RootElement, "AiEditor", cancellationToken);
        if (result.Value is not { ValueKind: JsonValueKind.Object } output ||
            !output.TryGetProperty("plan", out var plan) || plan.ValueKind != JsonValueKind.String ||
            plan.GetString() is not { Length: > 0 and <= 32000 } json)
            throw new JsonException("Invalid or unavailable AI proposal.");
        return Plan.Parse(json);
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
