using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Rodaje.AiMedia;

internal static class AiMediaProviders
{
    internal const string Fal = "fal";
    internal const string Custom = "custom";
    internal const string Gemini = "gemini";
    internal const string Image = "fal-ai/flux/schnell";
    internal const string Video = "fal-ai/kling-video/v2.6/pro/text-to-video";
    internal const string AddonVersion = "1.3.0";
    internal static readonly HttpClient Client = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        UseDefaultCredentials = false,
    }) { Timeout = TimeSpan.FromSeconds(30) };

    private static readonly HttpClient LoopbackClient = new(new HttpClientHandler
    {
        AllowAutoRedirect = false, UseCookies = false, UseProxy = false,
    }) { Timeout = TimeSpan.FromSeconds(30) };

    internal static HttpClient ClientFor(Uri? url) => url is not null && NoKey(url) ? LoopbackClient : Client;

    private static bool IsLocal(Uri url) => url.IdnHost == "localhost" ||
        (IPAddress.TryParse(url.IdnHost.Trim('[', ']'), out IPAddress? address) && IPAddress.IsLoopback(address));

    internal static bool NoKey(Uri url) => url.Scheme == Uri.UriSchemeHttp && IsLocal(url);

    internal static bool ValidProfileId(string? id) => id == Custom || Guid.TryParseExact(id, "N", out _);

    internal static Uri? Endpoint(string? value, string type)
    {
        Uri? url = BaseUrl(value);
        if (type == Gemini)
            return url is not null && url.Host == "generativelanguage.googleapis.com" && url.Port == 443 ? url : null;
        if (type != Custom) return null;
        if (url is not null) return url;
        if (value is null || value.Length > 512 || !Uri.TryCreate(value.Trim(), UriKind.Absolute, out Uri? local) ||
            local.Scheme != Uri.UriSchemeHttp || !IsLocal(local) || local.UserInfo.Length != 0 ||
            local.Query.Length != 0 || local.Fragment.Length != 0) return null;
        var normalized = new UriBuilder(local);
        if (local.Host == "localhost") normalized.Host = "127.0.0.1";
        return new Uri(normalized.Uri.AbsoluteUri.TrimEnd('/') + '/', UriKind.Absolute);
    }

    internal static string ProfileTarget(string id, Uri url) => id == Custom
        ? CredentialTarget(url)
        : "RodajeEN/AI-Media/profiles/" + id + "/" +
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url.AbsoluteUri)));

    internal static string? ProfileKey(string? id, Uri url) => NoKey(url) ? "" :
        id is null ? Key(Custom, url) : FalCredential.Read(ProfileTarget(id, url));

    internal static Uri? BaseUrl(string? url)
    {
        if (url is null || url.Length > 512 || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri? uri) ||
            uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 ||
            uri.Host.Length == 0)
        {
            return null;
        }

        return new Uri(uri.AbsoluteUri.TrimEnd('/') + '/', UriKind.Absolute);
    }

    internal static string CredentialTarget(Uri url) => "RodajeEN/AI-Media/custom/" +
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url.AbsoluteUri)));

    internal static string[] Models(string? value, bool fal) => (value ?? "").Split([',', '\r', '\n'],
        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Where(x => IsModel(x, fal)).Distinct(StringComparer.Ordinal).Take(20).ToArray();

    internal static bool IsModel(string? id, bool fal) =>
        id is { Length: > 0 and <= 160 } && char.IsAsciiLetterOrDigit(id[0]) &&
        id.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.' or '/' or ':') &&
        id.Split('/').All(s => s is not ("" or "." or "..")) &&
        (!fal || (id.Contains('/') && !id.Contains(':')));

    internal static bool GeminiModel(string id) => IsModel(id, fal: false) && !id.Contains('/') && !id.Contains(':');

    internal static string? Key(string provider, Uri? url) => provider == Fal ? FalCredential.GetKey() :
        url is null ? null : FalCredential.Read(CredentialTarget(url));

    internal static async Task<string> ProbeAsync(string provider, Uri? url, string key, string[] models,
        HttpClient client, CancellationToken token)
    {
        if (models.Length == 0 || (provider != Fal && url is null)) return "ModelMissing";
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            foreach (string id in models.Distinct(StringComparer.Ordinal))
            {
                if (!IsModel(id, provider == Fal) || (provider == Gemini && !GeminiModel(id))) return "ModelMissing";
                Uri endpoint = provider == Fal
                    ? new("https://api.fal.ai/v1/models?endpoint_id=" + Uri.EscapeDataString(id))
                    : new(url!, "models/" + Uri.EscapeDataString(id));
                using var request = Request(HttpMethod.Get, endpoint, provider, key);
                using HttpResponseMessage response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token)
                    .ConfigureAwait(false);
                if (!response.IsSuccessStatusCode) return TestStatus(response.StatusCode);
                using JsonDocument doc = await ReadBoundedJsonAsync(response, 1024 * 1024, deadline.Token).ConfigureAwait(false);
                var root = doc.RootElement;
                bool exists = provider == Fal
                    ? root.ValueKind == JsonValueKind.Object && root.TryGetProperty("endpoints", out JsonElement list) &&
                        list.ValueKind == JsonValueKind.Array && list.EnumerateArray().Any(item => ReadString(item, "endpoint_id") == id)
                    : provider == Gemini ? ReadString(root, "name") == "models/" + id : ReadString(root, "id") == id;
                if (!exists) return "ModelMissing";
            }

            if (provider == Fal)
            {
                // Authenticated read; a fresh request ID prevents fetching real request history.
                var path = new Uri("https://api.fal.ai/v1/models/requests/by-endpoint?limit=1&request_id=" +
                    Guid.NewGuid().ToString("D") + "&endpoint_id=" + Uri.EscapeDataString(models[0]));
                using var request = Request(HttpMethod.Get, path, provider, key);
                using HttpResponseMessage response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token)
                    .ConfigureAwait(false);
                if (!response.IsSuccessStatusCode) return TestStatus(response.StatusCode);
            }

            return "TestOk";
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException or OperationCanceledException or InvalidDataException)
        {
            return "TestFailed";
        }
    }

    internal static HttpRequestMessage Request(HttpMethod method, Uri uri, string provider, string key)
    {
        var request = new HttpRequestMessage(method, uri);
        if (key.Length != 0 && !NoKey(uri))
        {
            if (provider == Gemini) request.Headers.Add("x-goog-api-key", key);
            else request.Headers.Authorization = new AuthenticationHeaderValue(provider == Fal ? "Key" : "Bearer", key);
        }
        return request;
    }

    internal static string? ReadString(JsonElement value, string key) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(key, out JsonElement property) &&
        property.ValueKind == JsonValueKind.String ? property.GetString() : null;

    internal static async Task<JsonDocument> ReadBoundedJsonAsync(HttpResponseMessage response, int limit, CancellationToken token)
    {
        await using Stream source = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        using var copy = new MemoryStream();
        if (!await CopyBoundedAsync(source, copy, limit, token).ConfigureAwait(false)) throw new InvalidDataException();
        copy.Position = 0;
        return await JsonDocument.ParseAsync(copy, cancellationToken: token).ConfigureAwait(false);
    }

    internal static async Task<bool> CopyBoundedAsync(Stream source, Stream destination, int limit, CancellationToken token)
    {
        byte[] buffer = new byte[65536];
        int total = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, token).ConfigureAwait(false)) > 0)
        {
            if (read > limit - total) return false;
            total += read;
            await destination.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
        }
        return true;
    }

    private static string TestStatus(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "TestAuth",
        HttpStatusCode.NotFound => "ModelMissing",
        HttpStatusCode.PaymentRequired => "PaymentRequired",
        HttpStatusCode.TooManyRequests => "RateLimited",
        _ => "TestFailed",
    };
}
