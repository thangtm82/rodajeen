using System.Net;
using System.Net.Http;
using Rodaje.AiMedia;

namespace Rodaje.Module.GenerateMedia.Tests;

public sealed class ProviderProfileTests
{
    [Theory]
    [InlineData("http://192.168.1.2:8123/v1", "http://192.168.1.2:8123/v1/")]
    [InlineData("http://api.example.com:8123/v1", "http://api.example.com:8123/v1/")]
    [InlineData("http://localhost:8123/v1", "http://127.0.0.1:8123/v1/")]
    [InlineData("http://[::1]:8124/v1/", "http://[::1]:8124/v1/")]
    public static void PlainHttpUsesNoCredentials(string raw, string expected)
    {
        Uri endpoint = AiMediaProviders.Endpoint(raw, AiMediaProviders.Custom)!;
        Assert.Equal(expected, endpoint.AbsoluteUri);
        Assert.True(AiMediaProviders.NoKey(endpoint));
        using var request = AiMediaProviders.Request(HttpMethod.Get, endpoint, AiMediaProviders.Custom, "not-sent");
        Assert.Null(request.Headers.Authorization);
    }

    [Theory]
    [InlineData("ftp://example.com/v1")]
    [InlineData("http://localhost/v1#secret")]
    [InlineData("http://localhost/v1?token=secret")]
    [InlineData("http://localhost@external.example.com/v1")]
    public static void RejectsInvalidOrSensitiveEndpoints(string url) =>
        Assert.Null(AiMediaProviders.Endpoint(url, AiMediaProviders.Custom));

    [Fact]
    public static void CredentialsAreScopedToProfileAndEndpoint()
    {
        var image = AiMediaProviders.Endpoint("https://example.com/image/v1", AiMediaProviders.Custom)!;
        var video = AiMediaProviders.Endpoint("https://example.com/video/v1", AiMediaProviders.Custom)!;
        string id = Guid.NewGuid().ToString("N");
        Assert.NotEqual(AiMediaProviders.ProfileTarget(id, image), AiMediaProviders.ProfileTarget(id, video));
        Assert.NotEqual(AiMediaProviders.ProfileTarget(id, image), AiMediaProviders.ProfileTarget(Guid.NewGuid().ToString("N"), image));
        Assert.Equal(AiMediaProviders.CredentialTarget(image), AiMediaProviders.ProfileTarget("custom", image));
    }

    [Fact]
    public static async Task GeminiProbeChecksModelOnOfficialOrigin()
    {
        Assert.Null(AiMediaProviders.Endpoint("https://other.example.com/v1beta", AiMediaProviders.Gemini));
        var url = AiMediaProviders.Endpoint("https://generativelanguage.googleapis.com/v1beta", AiMediaProviders.Gemini);
        using var client = new HttpClient(new Stub(request =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("/v1beta/models/gemini-photo", request.RequestUri!.AbsolutePath);
            Assert.Equal("fake", Assert.Single(request.Headers.GetValues("x-goog-api-key")));
            Assert.Null(request.Headers.Authorization);
            return Json("""{"name":"models/gemini-photo"}""");
        }));
        Assert.Equal("TestOk", await AiMediaProviders.ProbeAsync(AiMediaProviders.Gemini, url, "fake",
            ["gemini-photo"], client, CancellationToken.None));
    }

    [Fact]
    public static async Task GeminiImageAcceptsValidatedJpeg()
    {
        var url = new Uri("https://generativelanguage.googleapis.com/v1beta/");
        using var client = new HttpClient(new Stub(request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/v1beta/models/gemini-photo:generateContent", request.RequestUri!.AbsolutePath);
            return Json("""{"candidates":[{"content":{"parts":[{"inlineData":{"mimeType":"image/jpeg","data":"/9j/"}}]}}]}""");
        }));
        DirectoryInfo dir = Directory.CreateTempSubdirectory("rodaje-ai-");
        try
        {
            string file = await GeminiMediaGenerator.GenerateAsync(client, url, "fake", "gemini-photo", "Mountain",
                false, "1:1", dir.FullName, TimeSpan.Zero, CancellationToken.None);
            Assert.Equal(".jpg", Path.GetExtension(file));
        }
        finally { dir.Delete(recursive: true); }
    }

    [Fact]
    public static async Task VeoPollsAndDownloadsFromOfficialOrigin()
    {
        var url = new Uri("https://generativelanguage.googleapis.com/v1beta/");
        using var client = new HttpClient(new Stub(request =>
        {
            Assert.Equal(url.Host, request.RequestUri!.Host);
            return request.RequestUri.AbsolutePath switch
            {
                "/v1beta/models/veo-video:predictLongRunning" => Json("""{"name":"models/veo-video/operations/op_123"}"""),
                "/v1beta/models/veo-video/operations/op_123" => Json("""{"name":"models/veo-video/operations/op_123","done":true,"response":{"generateVideoResponse":{"generatedSamples":[{"video":{"uri":"https://generativelanguage.googleapis.com/v1beta/files/file123:download?alt=media"}}]}}}"""),
                "/v1beta/files/file123:download" => new(HttpStatusCode.OK) { Content = new ByteArrayContent([0, 0, 0, 0, 102, 116, 121, 112]) },
                _ => throw new InvalidOperationException(),
            };
        }));
        DirectoryInfo dir = Directory.CreateTempSubdirectory("rodaje-ai-");
        try
        {
            string file = await GeminiMediaGenerator.GenerateAsync(client, url, "fake", "veo-video", "Mountain",
                true, "16:9", dir.FullName, TimeSpan.Zero, CancellationToken.None);
            Assert.Equal(".mp4", Path.GetExtension(file));
        }
        finally { dir.Delete(recursive: true); }
    }

    private static HttpResponseMessage Json(string value) => new(HttpStatusCode.OK) { Content = new StringContent(value) };

    private sealed class Stub(Func<HttpRequestMessage, HttpResponseMessage> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(send(request));
    }
}
