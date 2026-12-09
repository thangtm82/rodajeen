using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Rodaje.AiMedia;

namespace Rodaje.Module.GenerateMedia;

internal sealed class MediaProviderException(string key) : Exception(key)
{
    internal string Key { get; } = key;
}

/// <summary>fal queue integration. Only the queue receives the API credential.</summary>
internal static class FalMediaGenerator
{
    internal const string ImageModel = AiMediaProviders.Image;
    internal const string VideoModel = AiMediaProviders.Video;
    private const int MaxJsonBytes = 2 * 1024 * 1024;
    private static readonly HttpClient Client = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
    })
    {
        Timeout = TimeSpan.FromSeconds(30),
    };

    internal static JsonObject BuildRequest(string prompt, bool video, string aspectRatio)
    {
        if (string.IsNullOrWhiteSpace(prompt) || prompt.Length > 2500)
        {
            throw new MediaProviderException("InvalidPrompt");
        }

        var result = new JsonObject { ["prompt"] = prompt };
        if (aspectRatio is not ("9:16" or "16:9" or "1:1"))
        {
            throw new MediaProviderException("InvalidAspect");
        }

        if (video)
        {
            result["aspect_ratio"] = aspectRatio;
            result["duration"] = "5";
            result["generate_audio"] = false;
        }
        else
        {
            int width = aspectRatio == "16:9" ? 1280 : aspectRatio == "9:16" ? 720 : 1024;
            int height = aspectRatio == "9:16" ? 1280 : aspectRatio == "16:9" ? 720 : 1024;
            result["image_size"] = new JsonObject { ["width"] = width, ["height"] = height };
            result["num_images"] = 1;
            result["output_format"] = "png";
        }

        return result;
    }

    internal static Task<string> GenerateAsync(string apiKey, string prompt, bool video, string aspectRatio,
        string staging, CancellationToken token) =>
        GenerateAsync(Client, TimeSpan.FromSeconds(2), apiKey, prompt, video, aspectRatio, staging, token);

    internal static Task<string> GenerateModelAsync(string model, string apiKey, string prompt, bool video, string ratio,
        string staging, CancellationToken token) =>
        GenerateAsync(Client, TimeSpan.FromSeconds(2), apiKey, prompt, video, ratio, staging, token, model);

    internal static async Task<string> GenerateAsync(HttpClient client, TimeSpan pollInterval, string apiKey, string prompt,
        bool video, string aspectRatio, string staging, CancellationToken token, string? selected = null)
    {
        if (string.IsNullOrWhiteSpace(apiKey) || apiKey.Any(char.IsControl))
        {
            throw new MediaProviderException("MissingKey");
        }

        JsonObject body = BuildRequest(prompt, video, aspectRatio);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromMinutes(20));
        CancellationToken job = deadline.Token;

        string model = selected ?? (video ? VideoModel : ImageModel);
        if (!AiMediaProviders.IsModel(model, fal: true)) throw new MediaProviderException("ModelMissing");
        using var submit = new HttpRequestMessage(HttpMethod.Post, new Uri("https://queue.fal.run/" + model))
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        submit.Headers.TryAddWithoutValidation("X-Fal-No-Retry", "1");
        using JsonDocument queued = await SendJsonAsync(client, submit, apiKey, job).ConfigureAwait(false);
        Uri statusUri = ReadTrustedUri(queued.RootElement, "status_url", queue: true);
        Uri resultUri = ReadTrustedUri(queued.RootElement, "response_url", queue: true);
        if (!Guid.TryParse(ReadString(queued.RootElement, "request_id"), out Guid requestId) ||
            !resultUri.AbsolutePath.EndsWith("/requests/" + requestId.ToString("D"), StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(statusUri.AbsolutePath, resultUri.AbsolutePath + "/status", StringComparison.Ordinal))
        {
            throw new MediaProviderException("InvalidResponse");
        }

        for (;;)
        {
            await Task.Delay(pollInterval, job).ConfigureAwait(false);
            using var statusRequest = new HttpRequestMessage(HttpMethod.Get, statusUri);
            using JsonDocument status = await SendJsonAsync(client, statusRequest, apiKey, job).ConfigureAwait(false);
            string? state = ReadString(status.RootElement, "status");
            if (state == "COMPLETED")
            {
                break;
            }

            if (state is not ("IN_QUEUE" or "IN_PROGRESS"))
            {
                throw new MediaProviderException("ProviderFailed");
            }
        }

        using var resultRequest = new HttpRequestMessage(HttpMethod.Get, resultUri);
        using JsonDocument result = await SendJsonAsync(client, resultRequest, apiKey, job).ConfigureAwait(false);
        Uri media = FindOutput(result.RootElement, video);
        // Never forward the API key to the CDN or follow redirects carrying credentials.
        using HttpResponseMessage output = await client.GetAsync(media, HttpCompletionOption.ResponseHeadersRead, job).ConfigureAwait(false);
        CheckStatus(output);
        string extension = video ? ".mp4" : ".png";
        string path = Path.Combine(staging, "rodaje-ai-" + Guid.NewGuid().ToString("N") + extension);
        await using Stream source = await output.Content.ReadAsStreamAsync(job).ConfigureAwait(false);
        await using FileStream destination = new(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, useAsync: true);
        await CopyBoundedAsync(source, destination, video ? 512 * 1024 * 1024 : 32 * 1024 * 1024, job).ConfigureAwait(false);
        destination.Position = 0;
        byte[] signature = new byte[12];
        int length = await destination.ReadAtLeastAsync(signature, signature.Length, false, job).ConfigureAwait(false);
        if (!HasSignature(signature.AsSpan(0, length), extension))
        {
            throw new MediaProviderException("InvalidMedia");
        }

        return path;
    }

    internal static Uri FindOutput(JsonElement result, bool video)
    {
        if (result.ValueKind == JsonValueKind.Object)
        {
            if (video && result.TryGetProperty("video", out JsonElement file))
            {
                return ReadTrustedUri(file, "url", queue: false);
            }

            if (!video && result.TryGetProperty("images", out JsonElement images) &&
                images.ValueKind == JsonValueKind.Array && images.GetArrayLength() > 0)
            {
                return ReadTrustedUri(images[0], "url", queue: false);
            }
        }

        throw new MediaProviderException(video ? "NoVideo" : "NoImage");
    }

    internal static Uri ReadTrustedUri(JsonElement value, string property, bool queue)
    {
        if (!Uri.TryCreate(ReadString(value, property), UriKind.Absolute, out Uri? uri) ||
            uri.Scheme != Uri.UriSchemeHttps || uri.Port != 443 || uri.UserInfo.Length != 0 ||
            (queue ? uri.Host != "queue.fal.run" : uri.Host != "fal.media" && !uri.Host.EndsWith(".fal.media", StringComparison.Ordinal)))
        {
            throw new MediaProviderException("InvalidResponse");
        }

        return uri;
    }

    private static string? ReadString(JsonElement value, string property) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(property, out JsonElement text) &&
        text.ValueKind == JsonValueKind.String ? text.GetString() : null;

    private static async Task<JsonDocument> SendJsonAsync(HttpClient client, HttpRequestMessage request, string key, CancellationToken token)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Key", key);
        using HttpResponseMessage response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        CheckStatus(response);
        return await ReadJsonAsync(response, token).ConfigureAwait(false);
    }

    private static void CheckStatus(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw new MediaProviderException(response.StatusCode switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "InvalidKey",
                HttpStatusCode.PaymentRequired => "PaymentRequired",
                HttpStatusCode.TooManyRequests => "RateLimited",
                _ => "ProviderFailed",
            });
        }
    }

    internal static bool HasSignature(ReadOnlySpan<byte> bytes, string extension) => extension switch
    {
        ".png" => bytes.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
        ".jpg" or ".jpeg" => bytes.StartsWith(new byte[] { 255, 216, 255 }),
        ".mp4" => bytes.Length >= 8 && bytes[4..8].SequenceEqual("ftyp"u8),
        ".webm" => bytes.StartsWith(new byte[] { 26, 69, 223, 163 }),
        _ => false,
    };

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage reply, CancellationToken token)
    {
        await using Stream stream = await reply.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        using var copy = new MemoryStream();
        await CopyBoundedAsync(stream, copy, MaxJsonBytes, token).ConfigureAwait(false);
        copy.Position = 0;
        return await JsonDocument.ParseAsync(copy, cancellationToken: token).ConfigureAwait(false);
    }

    private static async Task CopyBoundedAsync(Stream source, Stream destination, int limit, CancellationToken token)
    {
        byte[] buffer = new byte[65536];
        int total = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, token).ConfigureAwait(false)) > 0)
        {
            if (read > limit - total)
            {
                throw new MediaProviderException("TooLarge");
            }

            total += read;
            await destination.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
        }
    }
}
