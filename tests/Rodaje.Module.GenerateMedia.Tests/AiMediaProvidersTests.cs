using System.Net;
using System.Net.Http;
using Rodaje.AiMedia;

namespace Rodaje.Module.GenerateMedia.Tests;

public sealed class AiMediaProvidersTests
{
    [Theory]
    [InlineData("http://example.org/v1")]
    [InlineData("https://user:secret@example.org/v1")]
    [InlineData("https://example.org/v1?api_key=secret")]
    [InlineData("https://example.org/v1#secret")]
    public static void RejectsPlaintextOrSensitiveUrls(string url) => Assert.Null(AiMediaProviders.BaseUrl(url));

    [Fact]
    public static void ModelsAndCredentialsKeepProviderBoundaries()
    {
        var first = AiMediaProviders.BaseUrl("https://example.org/v1")!;
        var equivalent = AiMediaProviders.BaseUrl("https://EXAMPLE.org/v1/")!;
        Assert.Equal(AiMediaProviders.CredentialTarget(first), AiMediaProviders.CredentialTarget(equivalent));
        Assert.NotEqual(AiMediaProviders.CredentialTarget(first),
            AiMediaProviders.CredentialTarget(AiMediaProviders.BaseUrl("https://other.example.org/v1")!));
        Assert.Equal(["fal-ai/flux/schnell"], AiMediaProviders.Models("fal-ai/flux/schnell, fal-ai/../bad, fal-ai/flux/schnell", fal: true));
        Assert.Equal(["image-a", "vendor/image-b"], AiMediaProviders.Models("image-a, vendor/image-b", fal: false));
    }

    [Fact]
    public static async Task CustomProbeChecksExactModelWithNoGeneration()
    {
        using var client = new HttpClient(new Stub(request =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("https://example.org/v1/models/vendor%2Fimage", request.RequestUri!.AbsoluteUri);
            Assert.Equal("Bearer fake", request.Headers.Authorization!.ToString());
            return Json("""{"id":"vendor/image"}""");
        }));
        Assert.Equal("TestOk", await AiMediaProviders.ProbeAsync(AiMediaProviders.Custom,
            AiMediaProviders.BaseUrl("https://example.org/v1"), "fake", ["vendor/image"], client, CancellationToken.None));
    }

    [Fact]
    public static async Task FalProbeDoesNotTreatPublicModelListingAsProofOfAuth()
    {
        using var client = new HttpClient(new Stub(request =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("Key fake", request.Headers.Authorization!.ToString());
            Assert.Equal("api.fal.ai", request.RequestUri!.Host);
            return request.RequestUri.AbsolutePath == "/v1/models" ? Json("""{"endpoints":[{"endpoint_id":"fal-ai/some-model"}]}""") :
                new HttpResponseMessage(HttpStatusCode.Unauthorized);
        }));
        Assert.Equal("TestAuth", await AiMediaProviders.ProbeAsync(AiMediaProviders.Fal, null, "fake",
            ["fal-ai/some-model"], client, CancellationToken.None));
    }

    [Fact]
    public static async Task CustomImageUsesConfiguredModelAndValidatesPng()
    {
        byte[] png = [137, 80, 78, 71, 13, 10, 26, 10];
        using var client = new HttpClient(new Stub(request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/v1/images/generations", request.RequestUri!.AbsolutePath);
            Assert.Equal("Bearer fake", request.Headers.Authorization!.ToString());
            return Json($$"""{"data":[{"b64_json":"{{Convert.ToBase64String(png)}}"}]}""");
        }));
        DirectoryInfo staging = Directory.CreateTempSubdirectory("rodaje-ai-");
        try
        {
            string file = await CompatibleMediaGenerator.GenerateAsync(client, new Uri("https://example.org/v1/"), "fake",
                "custom-image", "a foggy river", false, "1:1", staging.FullName, TimeSpan.Zero, CancellationToken.None);
            Assert.Equal(".png", Path.GetExtension(file));
            Assert.Equal(png, await File.ReadAllBytesAsync(file));
        }
        finally { staging.Delete(recursive: true); }
    }

    [Fact]
    public static async Task CustomVideoPollsAndDownloadsOnlyFromConfiguredBase()
    {
        byte[] mp4 = [0, 0, 0, 0, 102, 116, 121, 112];
        int calls = 0;
        using var client = new HttpClient(new Stub(request =>
        {
            Assert.Equal("example.org", request.RequestUri!.Host);
            Assert.Equal("Bearer fake", request.Headers.Authorization!.ToString());
            calls++;
            if (calls == 1)
            {
                Assert.Equal(HttpMethod.Post, request.Method);
                Assert.Equal("/v1/videos", request.RequestUri.AbsolutePath);
                return Json("""{"id":"video_123","status":"queued","status_url":"https://different.example.org/"}""");
            }
            Assert.Equal(HttpMethod.Get, request.Method);
            if (calls == 2)
            {
                Assert.Equal("/v1/videos/video_123", request.RequestUri.AbsolutePath);
                return Json("""{"id":"video_123","status":"completed"}""");
            }
            Assert.Equal("/v1/videos/video_123/content", request.RequestUri.AbsolutePath);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(mp4) };
        }));
        DirectoryInfo staging = Directory.CreateTempSubdirectory("rodaje-ai-");
        try
        {
            string file = await CompatibleMediaGenerator.GenerateAsync(client, new Uri("https://example.org/v1/"), "fake",
                "custom-video", "a foggy river", true, "9:16", staging.FullName, TimeSpan.Zero, CancellationToken.None);
            Assert.Equal(3, calls);
            Assert.Equal(".mp4", Path.GetExtension(file));
            Assert.Equal(mp4, await File.ReadAllBytesAsync(file));
        }
        finally { staging.Delete(recursive: true); }
    }

    private static HttpResponseMessage Json(string contents) => new(HttpStatusCode.OK) { Content = new StringContent(contents) };

    private sealed class Stub(Func<HttpRequestMessage, HttpResponseMessage> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(send(request));
    }
}
