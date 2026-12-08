using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Rodaje.AiMedia;

namespace Rodaje.Module.GenerateMedia;

// Supports the OpenAI-compatible image and asynchronous video contracts, not arbitrary HTTP APIs.
internal static class CompatibleMediaGenerator
{
    internal static async Task<string> GenerateAsync(HttpClient client, Uri url, string key, string model, string prompt,
        bool video, string ratio, string staging, TimeSpan poll, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMinutes(20));
        CancellationToken job = timeout.Token;
        string path = Path.Combine(staging, "rodaje-ai-" + Guid.NewGuid().ToString("N") + (video ? ".mp4" : ".png"));
        if (video)
        {
            string size = ratio switch
            {
                "9:16" => "720x1280",
                "16:9" => "1280x720",
                _ => throw new MediaProviderException("InvalidAspect"),
            };
            using var submit = AiMediaProviders.Request(HttpMethod.Post, new Uri(url, "videos"), AiMediaProviders.Custom, key);
            var form = new MultipartFormDataContent();
            form.Add(new StringContent(model), "model");
            form.Add(new StringContent(prompt), "prompt");
            form.Add(new StringContent(size), "size");
            form.Add(new StringContent("4"), "seconds");
            submit.Content = form;
            using JsonDocument initial = await JsonAsync(client, submit, 1024 * 1024, job).ConfigureAwait(false);
            string? id = AiMediaProviders.ReadString(initial.RootElement, "id");
            string? state = AiMediaProviders.ReadString(initial.RootElement, "status");
            if (id is not { Length: > 0 and <= 128 } || !id.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-'))
            {
                throw new MediaProviderException("InvalidResponse");
            }

            while (state != "completed")
            {
                if (state is not ("queued" or "in_progress")) throw new MediaProviderException("ProviderFailed");
                await Task.Delay(poll, job).ConfigureAwait(false);
                using var request = AiMediaProviders.Request(HttpMethod.Get, new Uri(url, "videos/" + id), AiMediaProviders.Custom, key);
                using JsonDocument progress = await JsonAsync(client, request, 1024 * 1024, job).ConfigureAwait(false);
                if (AiMediaProviders.ReadString(progress.RootElement, "id") != id) throw new MediaProviderException("InvalidResponse");
                state = AiMediaProviders.ReadString(progress.RootElement, "status");
            }

            using var download = AiMediaProviders.Request(HttpMethod.Get, new Uri(url, $"videos/{id}/content"), AiMediaProviders.Custom, key);
            using var response = await client.SendAsync(download, HttpCompletionOption.ResponseHeadersRead, job).ConfigureAwait(false);
            Check(response);
            await using Stream source = await response.Content.ReadAsStreamAsync(job).ConfigureAwait(false);
            await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, true);
            if (!await AiMediaProviders.CopyBoundedAsync(source, file, 512 * 1024 * 1024, job).ConfigureAwait(false))
                throw new MediaProviderException("TooLarge");
            file.Position = 0;
            byte[] signature = new byte[12];
            int count = await file.ReadAtLeastAsync(signature, signature.Length, false, job).ConfigureAwait(false);
            if (!FalMediaGenerator.HasSignature(signature.AsSpan(0, count), ".mp4")) throw new MediaProviderException("InvalidMedia");
        }
        else
        {
            var body = new JsonObject
            {
                ["model"] = model,
                ["prompt"] = prompt,
                ["n"] = 1,
                ["size"] = ratio switch { "9:16" => "1024x1536", "16:9" => "1536x1024", _ => "1024x1024" },
                ["output_format"] = "png",
            };
            using var submit = AiMediaProviders.Request(HttpMethod.Post, new Uri(url, "images/generations"), AiMediaProviders.Custom, key);
            submit.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
            using JsonDocument result = await JsonAsync(client, submit, 44 * 1024 * 1024, job).ConfigureAwait(false);
            if (result.RootElement.ValueKind != JsonValueKind.Object ||
                !result.RootElement.TryGetProperty("data", out JsonElement data) || data.ValueKind != JsonValueKind.Array ||
                data.GetArrayLength() == 0 || AiMediaProviders.ReadString(data[0], "b64_json") is not { } encoded)
                throw new MediaProviderException("NoImage");
            byte[] bytes;
            try { bytes = Convert.FromBase64String(encoded); }
            catch (FormatException) { throw new MediaProviderException("InvalidMedia"); }
            if (bytes.Length > 32 * 1024 * 1024) throw new MediaProviderException("TooLarge");
            if (!FalMediaGenerator.HasSignature(bytes, ".png")) throw new MediaProviderException("InvalidMedia");
            await File.WriteAllBytesAsync(path, bytes, job).ConfigureAwait(false);
        }
        return path;
    }

    private static async Task<JsonDocument> JsonAsync(HttpClient client, HttpRequestMessage request, int limit, CancellationToken token)
    {
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        Check(response);
        try { return await AiMediaProviders.ReadBoundedJsonAsync(response, limit, token).ConfigureAwait(false); }
        catch (InvalidDataException) { throw new MediaProviderException("TooLarge"); }
    }

    private static void Check(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
            throw new MediaProviderException(response.StatusCode switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "InvalidKey",
                HttpStatusCode.NotFound => "ModelMissing",
                HttpStatusCode.PaymentRequired => "PaymentRequired",
                HttpStatusCode.TooManyRequests => "RateLimited",
                _ => "ProviderFailed",
            });
    }
}
