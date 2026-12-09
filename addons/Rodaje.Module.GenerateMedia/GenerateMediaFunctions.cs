using System.ComponentModel;
using System.Text.Json;
using Rodaje.AiMedia;
using System.Text.Json.Nodes;
using Rodaje.Modules.Protocol;

namespace Rodaje.Module.GenerateMedia;

internal static class GenerateMediaFunctions
{
    internal const string ModuleId = "modulo-generar-media";
    internal const string Image = "generate-image";
    internal const string Video = "generate-video";
    internal static readonly ModuleInfo Info = new(ModuleId, AiMediaProviders.AddonVersion, "Generate Media with AI",
    [
        new FunctionInfo(Image, "Generate image via fal.ai", ReportsProgress: false),
        new FunctionInfo(Video, "Generate video via fal.ai", ReportsProgress: false),
    ], Device: "cpu");

    internal static ValueTask<ModuleOutput> InvokeAsync(ModuleCall call, CancellationToken token)
    {
        try
        {
            if (call.Parameters is not { ValueKind: JsonValueKind.Object } request)
                return ValueTask.FromResult(Output("errorKey", "InvalidResponse"));

            string provider = ReadString(request, "provider") ?? AiMediaProviders.Fal;
            if (provider is AiMediaProviders.Custom or AiMediaProviders.Gemini)
            {
                string? profile = ReadString(request, "profile");
                Uri? url = AiMediaProviders.Endpoint(ReadString(request, "baseUrl"), provider);
                string? model = ReadString(request, "model");
                if (url is null || model is null || !AiMediaProviders.IsModel(model, fal: false) ||
                    (provider == AiMediaProviders.Gemini && !AiMediaProviders.GeminiModel(model)) ||
                    (profile is not null && !AiMediaProviders.ValidProfileId(profile)))
                    return ValueTask.FromResult(Output("errorKey", "ModelMissing"));

                return InvokeAsync(call.Function, request, AiMediaProviders.ProfileKey(profile, url),
                    (key, prompt, video, ratio, staging, ct) => provider == AiMediaProviders.Gemini
                        ? GeminiMediaGenerator.GenerateAsync(AiMediaProviders.ClientFor(url), url, key, model, prompt, video, ratio, staging, TimeSpan.FromSeconds(2), ct)
                        : CompatibleMediaGenerator.GenerateAsync(AiMediaProviders.ClientFor(url), url, key, model, prompt, video, ratio, staging, TimeSpan.FromSeconds(2), ct),
                    token, allowEmptyKey: AiMediaProviders.NoKey(url));
            }
            if (provider != AiMediaProviders.Fal)
                return ValueTask.FromResult(Output("errorKey", "InvalidResponse"));
            string? falModel = ReadString(request, "model");
            return InvokeAsync(call.Function, request, FalCredential.GetKey(), falModel is null ? FalMediaGenerator.GenerateAsync :
                (key, prompt, video, ratio, staging, ct) => FalMediaGenerator.GenerateModelAsync(
                    falModel, key, prompt, video, ratio, staging, ct), token);
        }
        catch (Win32Exception)
        {
            return ValueTask.FromResult(Output("errorKey", "CredentialUnavailable"));
        }
    }

    internal static async ValueTask<ModuleOutput> InvokeAsync(string function, JsonElement? parameters, string? apiKey,
        Func<string, string, bool, string, string, CancellationToken, Task<string>> generate, CancellationToken token, bool allowEmptyKey = false)
    {
        if (function is not (Image or Video) || parameters is not { ValueKind: JsonValueKind.Object } request)
        {
            return Output("errorKey", "InvalidResponse");
        }

        string? prompt = ReadString(request, "prompt");
        if (string.IsNullOrWhiteSpace(prompt) || prompt.Length > 2500)
        {
            return Output("errorKey", "InvalidPrompt");
        }

        string? aspect = ReadString(request, "aspectRatio");
        if (aspect is not ("9:16" or "16:9" or "1:1"))
        {
            return Output("errorKey", "InvalidAspect");
        }

        string? staging = ReadString(request, "staging");
        try
        {
            if (StagingDirectory(staging) is not { } directory)
            {
                return Output("errorKey", "InvalidStaging");
            }

            if (string.IsNullOrWhiteSpace(apiKey) && !allowEmptyKey)
            {
                return Output("errorKey", "MissingKey");
            }

            token.ThrowIfCancellationRequested();
            string file = await generate(apiKey ?? "", prompt, function == Video, aspect, directory, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            return Output("fileName", Path.GetFileName(file));
        }
        catch (MediaProviderException ex)
        {
            return Output("errorKey", ex.Key);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return Output("errorKey", "ProviderTimeout");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidOperationException)
        {
            // Do not propagate provider exception messages: they can contain URLs or request details.
            return Output("errorKey", "CheckSetup");
        }
    }

    private static string? StagingDirectory(string? path)
    {
        if (!Path.IsPathFullyQualified(path.AsSpan()))
        {
            return null;
        }

        string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path!));
        string parent = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath()));
        StringComparison pathComparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return Path.GetFileName(full).StartsWith("rodaje-ai-", StringComparison.Ordinal) &&
            string.Equals(Path.GetDirectoryName(full), parent, pathComparison) &&
            Directory.Exists(full) &&
            (File.GetAttributes(full) & FileAttributes.ReparsePoint) == 0 ? full : null;
    }

    private static string? ReadString(JsonElement request, string name) =>
        request.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static ModuleOutput Output(string key, string value)
    {
        using JsonDocument document = JsonDocument.Parse(new JsonObject { [key] = value }.ToJsonString());
        return new ModuleOutput(document.RootElement.Clone());
    }
}
