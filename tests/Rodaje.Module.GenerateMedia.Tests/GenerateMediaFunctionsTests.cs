using System.Text.Json;
using System.Text.Json.Nodes;
using Rodaje.Modules.Protocol;

namespace Rodaje.Module.GenerateMedia.Tests;

public sealed class GenerateMediaFunctionsTests
{
    [Theory]
    [InlineData(GenerateMediaFunctions.Image, ".png")]
    [InlineData(GenerateMediaFunctions.Video, ".mp4")]
    public static async Task ReturnsOnlyFileNameAndForwardsInputs(string function, string extension)
    {
        DirectoryInfo staging = Directory.CreateTempSubdirectory("rodaje-ai-");
        try
        {
            using JsonDocument request = Request(staging.FullName);
            ModuleOutput response = await GenerateMediaFunctions.InvokeAsync(function, request.RootElement, "fake-key",
                (key, prompt, video, ratio, directory, token) =>
                {
                    Assert.Equal("fake-key", key);
                    Assert.Equal("Sông buổi sáng", prompt);
                    Assert.Equal(function == GenerateMediaFunctions.Video, video);
                    Assert.Equal("9:16", ratio);
                    Assert.Equal(staging.FullName, directory);
                    Assert.Equal(CancellationToken.None, token);
                    return Task.FromResult(Path.Combine(directory, "result" + extension));
                }, CancellationToken.None);
            JsonProperty output = Assert.Single(response.Value!.Value.EnumerateObject());
            Assert.Equal("fileName", output.Name);
            Assert.Equal("result" + extension, output.Value.GetString());
        }
        finally
        {
            staging.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("InvalidStaging")]
    [InlineData("MissingKey")]
    [InlineData("InvalidPrompt")]
    [InlineData("InvalidAspect")]
    public static async Task InvalidRequestsDoNotCallProvider(string error)
    {
        DirectoryInfo staging = Directory.CreateTempSubdirectory("rodaje-ai-");
        try
        {
            using JsonDocument request = Request(
                error == "InvalidStaging" ? "rodaje-ai-relative" : staging.FullName,
                error == "InvalidPrompt" ? "" : "Sông buổi sáng",
                error == "InvalidAspect" ? "3:2" : "9:16");
            ModuleOutput response = await GenerateMediaFunctions.InvokeAsync(GenerateMediaFunctions.Image, request.RootElement,
                error == "MissingKey" ? null : "fake-key", static (_, _, _, _, _, _) => throw new InvalidOperationException("Provider called"),
                CancellationToken.None);
            AssertError(response, error);
        }
        finally
        {
            staging.Delete(recursive: true);
        }
    }

    [Fact]
    public static async Task ProviderTimeoutDoesNotLookLikeUserCancellation()
    {
        DirectoryInfo staging = Directory.CreateTempSubdirectory("rodaje-ai-");
        try
        {
            using JsonDocument request = Request(staging.FullName);
            ModuleOutput timedOut = await GenerateMediaFunctions.InvokeAsync(GenerateMediaFunctions.Image, request.RootElement,
                "fake-key", static (_, _, _, _, _, _) => throw new OperationCanceledException(), CancellationToken.None);
            AssertError(timedOut, "ProviderTimeout");

            using var cancel = new CancellationTokenSource();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
                await GenerateMediaFunctions.InvokeAsync(GenerateMediaFunctions.Image, request.RootElement, "fake-key",
                    (_, _, _, _, _, token) =>
                    {
                        cancel.Cancel();
                        token.ThrowIfCancellationRequested();
                        throw new InvalidOperationException("Cancellation was not propagated");
                    }, cancel.Token));
        }
        finally
        {
            staging.Delete(recursive: true);
        }
    }

    [Fact]
    public static async Task DoesNotExposeProviderDiagnostic()
    {
        DirectoryInfo staging = Directory.CreateTempSubdirectory("rodaje-ai-");
        try
        {
            using JsonDocument request = Request(staging.FullName);
            ModuleOutput response = await GenerateMediaFunctions.InvokeAsync(GenerateMediaFunctions.Image, request.RootElement,
                "fake-key", static (_, _, _, _, _, _) => throw new HttpRequestException("sensitive detail"), CancellationToken.None);
            AssertError(response, "CheckSetup");
            Assert.DoesNotContain("sensitive detail", response.Value!.Value.GetRawText(), StringComparison.Ordinal);
        }
        finally
        {
            staging.Delete(recursive: true);
        }
    }

    private static void AssertError(ModuleOutput response, string error)
    {
        JsonProperty value = Assert.Single(response.Value!.Value.EnumerateObject());
        Assert.Equal("errorKey", value.Name);
        Assert.Equal(error, value.Value.GetString());
    }

    private static JsonDocument Request(string staging, string prompt = "Sông buổi sáng", string aspectRatio = "9:16") =>
        JsonDocument.Parse(new JsonObject { ["staging"] = staging, ["prompt"] = prompt, ["aspectRatio"] = aspectRatio }.ToJsonString());
}
