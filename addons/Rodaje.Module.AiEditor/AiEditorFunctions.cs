using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Rodaje.Modules.Protocol;

namespace Rodaje.Module.AiEditor;

internal static class AiEditorFunctions
{
    internal static readonly ModuleInfo Info = new("modulo-ai-editor", "1.0.0", "AiEditor",
        [new FunctionInfo("plan-edits", "Propose video edits", ReportsProgress: false)], Device: "cpu");

    private static readonly HttpClient Client = new(new HttpClientHandler
    {
        AllowAutoRedirect = false, UseProxy = false, UseCookies = false,
    }) { Timeout = TimeSpan.FromSeconds(90), MaxResponseContentBufferSize = 65536 };

    internal static async ValueTask<ModuleOutput> InvokeAsync(ModuleCall call, CancellationToken token)
    {
        if (call.Function != "plan-edits" || call.Parameters is not { ValueKind: JsonValueKind.Object } p)
            return Output("errorKey", "InvalidRequest");
        string? prompt = Read(p, "prompt"), system = Read(p, "system"), model = Read(p, "model");
        if (string.IsNullOrWhiteSpace(prompt) || prompt.Length > 1000 ||
            string.IsNullOrWhiteSpace(system) || system.Length > 32000 ||
            string.IsNullOrWhiteSpace(model) || model.Length > 128 ||
            !model.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' or ':' or '/'))
            return Output("errorKey", "InvalidRequest");
        try
        {
            var request = new JsonObject
            {
                ["model"] = model, ["stream"] = false, ["format"] = "json",
                ["options"] = new JsonObject { ["temperature"] = 0, ["num_predict"] = 512 },
                ["system"] = system, ["prompt"] = prompt,
            };
            using var body = new StringContent(request.ToJsonString(), Encoding.UTF8, "application/json");
            using var response = await Client.PostAsync(new Uri("http://127.0.0.1:11434/api/generate"), body, token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
            var root = result.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("done", out var done) ||
                done.ValueKind != JsonValueKind.True || Read(root, "response") is not { Length: > 0 and <= 32000 } answer)
                return Output("errorKey", "InvalidResponse");
            return Output("plan", answer);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return Output("errorKey", "Timeout"); }
        catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException)
        { return Output("errorKey", "ProviderFailed"); }
    }

    private static string? Read(JsonElement p, string key) =>
        p.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static ModuleOutput Output(string key, string value)
    {
        using var doc = JsonDocument.Parse(new JsonObject { [key] = value }.ToJsonString());
        return new ModuleOutput(doc.RootElement.Clone());
    }
}
