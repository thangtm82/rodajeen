using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Rodaje.AiMedia;

namespace Rodaje.Module.GenerateMedia;

internal static class GeminiMediaGenerator
{
    internal static async Task<string> GenerateAsync(HttpClient client, Uri url, string key, string model, string prompt,
        bool video, string ratio, string staging, TimeSpan poll, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMinutes(20));
        CancellationToken ct = timeout.Token;
        if (video && ratio == "1:1") throw new MediaProviderException("InvalidAspect");
        JsonObject payload = video
            ? new() { ["instances"] = new JsonArray(new JsonObject { ["prompt"] = prompt }),
                ["parameters"] = new JsonObject { ["aspectRatio"] = ratio } }
            : new() { ["contents"] = new JsonArray(new JsonObject
                { ["parts"] = new JsonArray(new JsonObject { ["text"] = prompt }) }),
                ["generationConfig"] = new JsonObject { ["responseModalities"] = new JsonArray(JsonValue.Create("IMAGE")),
                    ["imageConfig"] = new JsonObject { ["aspectRatio"] = ratio } } };
        using var start = AiMediaProviders.Request(HttpMethod.Post, new Uri(url,
            $"models/{model}:" + (video ? "predictLongRunning" : "generateContent")), AiMediaProviders.Gemini, key);
        start.Content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json");
        using JsonDocument first = await ReadAsync(client, start, video ? 1024 * 1024 : 44 * 1024 * 1024, ct).ConfigureAwait(false);
        if (!video)
        {
            foreach (JsonElement candidate in Array(first.RootElement, "candidates"))
            foreach (JsonElement part in Array(Property(candidate, "content"), "parts"))
            {
                var image = Property(part, "inlineData");
                string? ext = AiMediaProviders.ReadString(image, "mimeType") switch
                {
                    "image/png" => ".png", "image/jpeg" => ".jpg", _ => null,
                };
                if (ext is null || AiMediaProviders.ReadString(image, "data") is not { } encoded) continue;
                byte[] bytes;
                try { bytes = Convert.FromBase64String(encoded); }
                catch (FormatException) { throw new MediaProviderException("InvalidMedia"); }
                if (bytes.Length > 32 * 1024 * 1024) throw new MediaProviderException("TooLarge");
                if (!FalMediaGenerator.HasSignature(bytes, ext)) throw new MediaProviderException("InvalidMedia");
                string file = StagingPath(staging, ext);
                await File.WriteAllBytesAsync(file, bytes, ct).ConfigureAwait(false);
                return file;
            }
            throw new MediaProviderException("NoImage");
        }

        if (AiMediaProviders.ReadString(first.RootElement, "name") is not { } operation ||
            !operation.StartsWith($"models/{model}/operations/", StringComparison.Ordinal) ||
            operation.Length > 400 || !operation.All(c => char.IsAsciiLetterOrDigit(c) || c is '/' or '_' or '-'))
            throw new MediaProviderException("InvalidResponse");

        for (;;)
        {
            await Task.Delay(poll, ct).ConfigureAwait(false);
            using var check = AiMediaProviders.Request(HttpMethod.Get, new Uri(url, operation), AiMediaProviders.Gemini, key);
            using JsonDocument result = await ReadAsync(client, check, 1024 * 1024, ct).ConfigureAwait(false);
            JsonElement root = result.RootElement;
            if (AiMediaProviders.ReadString(root, "name") != operation) throw new MediaProviderException("InvalidResponse");
            if (Property(root, "done").ValueKind != JsonValueKind.True) continue;
            if (Property(root, "error").ValueKind != JsonValueKind.Undefined) throw new MediaProviderException("ProviderFailed");
            JsonElement videoResponse = Property(Property(root, "response"), "generateVideoResponse");
            foreach (JsonElement sample in Array(videoResponse, "generatedSamples"))
            {
                string? raw = AiMediaProviders.ReadString(Property(sample, "video"), "uri");
                if (!Uri.TryCreate(raw, UriKind.Absolute, out Uri? download) || download.Scheme != Uri.UriSchemeHttps ||
                    download.Host != url.Host || download.Port != url.Port || download.UserInfo.Length != 0 ||
                    download.Fragment.Length != 0 || !download.AbsolutePath.StartsWith(url.AbsolutePath + "files/", StringComparison.Ordinal))
                    throw new MediaProviderException("InvalidResponse");
                using var request = AiMediaProviders.Request(HttpMethod.Get, download, AiMediaProviders.Gemini, key);
                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                Check(response);
                string file = StagingPath(staging, ".mp4");
                await using Stream source = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                await using var target = new FileStream(file, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, true);
                if (!await AiMediaProviders.CopyBoundedAsync(source, target, 512 * 1024 * 1024, ct).ConfigureAwait(false))
                    throw new MediaProviderException("TooLarge");
                target.Position = 0;
                byte[] bytes = new byte[12];
                int count = await target.ReadAtLeastAsync(bytes, bytes.Length, false, ct).ConfigureAwait(false);
                if (!FalMediaGenerator.HasSignature(bytes.AsSpan(0, count), ".mp4")) throw new MediaProviderException("InvalidMedia");
                return file;
            }
            throw new MediaProviderException("NoVideo");
        }
    }

    private static string StagingPath(string directory, string ext) =>
        Path.Combine(directory, "rodaje-ai-" + Guid.NewGuid().ToString("N") + ext);

    private static JsonElement Property(JsonElement value, string key) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(key, out JsonElement p) ? p : default;

    private static IEnumerable<JsonElement> Array(JsonElement value, string key)
    {
        JsonElement array = Property(value, key);
        if (array.ValueKind == JsonValueKind.Array)
            foreach (JsonElement item in array.EnumerateArray()) yield return item;
    }

    private static async Task<JsonDocument> ReadAsync(HttpClient client, HttpRequestMessage request, int limit, CancellationToken ct)
    {
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        Check(response);
        try { return await AiMediaProviders.ReadBoundedJsonAsync(response, limit, ct).ConfigureAwait(false); }
        catch (InvalidDataException) { throw new MediaProviderException("TooLarge"); }
    }

    private static void Check(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode) throw new MediaProviderException(response.StatusCode switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "InvalidKey",
            HttpStatusCode.NotFound => "ModelMissing",
            HttpStatusCode.PaymentRequired => "PaymentRequired",
            HttpStatusCode.TooManyRequests => "RateLimited",
            _ => "ProviderFailed",
        });
    }
}
