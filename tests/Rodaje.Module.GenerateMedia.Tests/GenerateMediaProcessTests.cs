using System.Text.Json;
using Rodaje.Modules.Protocol;

namespace Rodaje.Module.GenerateMedia.Tests;

public sealed class GenerateMediaProcessTests
{
    [Fact]
    public static async Task ModuleHandshakeAndFunctionDispatchDoNotRequirePaidApi()
    {
        string exe = Environment.GetEnvironmentVariable("RODAJE_GENERATE_MEDIA_EXE") is { Length: > 0 } published
            ? Path.GetFullPath(published)
            : Path.Combine(AppContext.BaseDirectory, "Rodaje.Module.GenerateMedia" + (OperatingSystem.IsWindows() ? ".exe" : ""));
        Assert.True(File.Exists(exe), $"Module executable not found: {exe}");
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        await using ModuleProcess module = await ModuleProcess.StartAsync(exe, cancellationToken: limit.Token);
        Assert.Equal(GenerateMediaFunctions.ModuleId, module.Client.Module.Id);
        string[] functions = [.. module.Client.Module.Functions.Select(x => x.Id)];
        Assert.Equal(new[] { GenerateMediaFunctions.Image, GenerateMediaFunctions.Video }, functions);

        // Missing prompt is rejected before reading a key or contacting fal.ai.
        using JsonDocument request = JsonDocument.Parse("""{"prompt":"","aspectRatio":"9:16"}""");
        foreach (string function in functions)
        {
            ModuleResult result = await module.Client.InvokeAsync(function, request.RootElement, cancellationToken: limit.Token);
            Assert.Equal("InvalidPrompt", result.Value!.Value.GetProperty("errorKey").GetString());
            Assert.Empty(result.Buffers);
        }
    }
}
