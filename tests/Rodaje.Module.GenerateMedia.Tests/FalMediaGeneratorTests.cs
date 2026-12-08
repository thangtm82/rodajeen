using System.Net;
using System.Net.Http;
using System.Text.Json;
using Rodaje.Module.GenerateMedia;

namespace Rodaje.Module.GenerateMedia.Tests;

public sealed class FalMediaGeneratorTests
{
    [Theory]
    [InlineData("9:16", 720, 1280)]
    [InlineData("16:9", 1280, 720)]
    [InlineData("1:1", 1024, 1024)]
    public static void ImageFormatsAndUnicodePromptArePreserved(string ratio, int width, int height)
    {
        const string prompt = "Tiếng Việt, español — \"quoted\"\nsecond line\\";
        var result = FalMediaGenerator.BuildRequest(prompt, video: false, ratio);
        Assert.Equal(prompt, result["prompt"]!.GetValue<string>());
        Assert.Equal(width, result["image_size"]!["width"]!.GetValue<int>());
        Assert.Equal(height, result["image_size"]!["height"]!.GetValue<int>());
        Assert.Equal("png", result["output_format"]!.GetValue<string>());
    }

    [Fact]
    public void EmptyPromptAndUnknownAspectAreRejected()
    {
        Assert.Equal("InvalidPrompt", Assert.Throws<MediaProviderException>(() =>
            FalMediaGenerator.BuildRequest(" ", video: false, "1:1")).Key);
        Assert.Equal("InvalidAspect", Assert.Throws<MediaProviderException>(() =>
            FalMediaGenerator.BuildRequest("a house", video: false, "3:2")).Key);
    }

    [Theory]
    [InlineData("http://queue.fal.run/job", true)]
    [InlineData("https://queue.fal.run.evil.invalid/job", true)]
    [InlineData("https://queue.fal.run@evil.invalid/job", true)]
    [InlineData("https://fauxfal.media/result", false)]
    [InlineData("https://v3b.fal.media:8188/result", false)]
    public static void UntrustedUrlsAreRejected(string url, bool queue)
    {
        using JsonDocument payload = JsonDocument.Parse(JsonSerializer.Serialize(new Dictionary<string, string> { ["url"] = url }));
        Assert.Equal("InvalidResponse", Assert.Throws<MediaProviderException>(() =>
            FalMediaGenerator.ReadTrustedUri(payload.RootElement, "url", queue)).Key);
    }

    [Fact]
    public void InvalidSignaturesAreRejected()
    {
        Assert.True(FalMediaGenerator.HasSignature([137, 80, 78, 71, 13, 10, 26, 10], ".png"));
        Assert.True(FalMediaGenerator.HasSignature([0, 0, 0, 24, 102, 116, 121, 112], ".mp4"));
        Assert.False(FalMediaGenerator.HasSignature("<html>"u8, ".png"));
        Assert.False(FalMediaGenerator.HasSignature([0, 0, 0, 0], ".mp4"));
    }

    [Theory]
    [InlineData(false, ".png")]
    [InlineData(true, ".mp4")]
    public static async Task QueuesPollsAndDownloadsWithoutSendingKeyToCdn(bool video, string extension)
    {
        string staging = Directory.CreateTempSubdirectory("rodaje-fal-test-").FullName;
        try
        {
            using var handler = new FalFixture(video);
            using var client = new HttpClient(handler);
            string output = await FalMediaGenerator.GenerateAsync(client, TimeSpan.Zero, "test-key", "cảnh phố", video,
                "9:16", staging, CancellationToken.None);
            Assert.Equal(staging, Path.GetDirectoryName(output));
            Assert.Equal(extension, Path.GetExtension(output));
            Assert.Equal(5, handler.Requests);
        }
        finally
        {
            Directory.Delete(staging, recursive: true);
        }
    }

    private sealed class FalFixture(bool video) : HttpMessageHandler
    {
        private const string Id = "e55f400f-f52e-4de5-a2ad-391ab6c63cb2";
        private const string ResultPath = "/fal-ai/model/requests/" + Id;
        private const string ResultUrl = "https://queue.fal.run" + ResultPath;
        internal int Requests { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            Uri uri = request.RequestUri!;
            if (uri.Host == "v3b.fal.media")
            {
                Assert.Null(request.Headers.Authorization);
                Assert.Equal(5, Requests);
                return Reply(new ByteArrayContent(video ? [0, 0, 0, 24, 102, 116, 121, 112] : [137, 80, 78, 71, 13, 10, 26, 10]));
            }

            Assert.Equal("queue.fal.run", uri.Host);
            Assert.Equal("Key test-key", request.Headers.Authorization?.ToString());
            if (request.Method == HttpMethod.Post)
            {
                Assert.Equal("/" + (video ? FalMediaGenerator.VideoModel : FalMediaGenerator.ImageModel), uri.AbsolutePath);
                using JsonDocument payload = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
                Assert.Equal("cảnh phố", payload.RootElement.GetProperty("prompt").GetString());
                if (video)
                {
                    Assert.Equal("5", payload.RootElement.GetProperty("duration").GetString());
                    Assert.Equal("9:16", payload.RootElement.GetProperty("aspect_ratio").GetString());
                    Assert.False(payload.RootElement.GetProperty("generate_audio").GetBoolean());
                }

                return JsonReply("{\"request_id\":\"" + Id + "\",\"response_url\":\"" + ResultUrl +
                    "\",\"status_url\":\"" + ResultUrl + "/status\"}");
            }

            if (uri.AbsolutePath == ResultPath + "/status")
            {
                return JsonReply(Requests == 2 ? """{"status":"IN_PROGRESS"}""" : """{"status":"COMPLETED"}""");
            }

            Assert.Equal(ResultPath, uri.AbsolutePath);
            return JsonReply(video
                ? """{"video":{"url":"https://v3b.fal.media/result.mp4"}}"""
                : """{"images":[{"url":"https://v3b.fal.media/result.png"}]}""");
        }

        private static HttpResponseMessage JsonReply(string content) => Reply(new StringContent(content));
        private static HttpResponseMessage Reply(HttpContent content) => new(HttpStatusCode.OK) { Content = content };
    }
}
