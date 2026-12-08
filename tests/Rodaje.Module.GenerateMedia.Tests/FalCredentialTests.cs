using Rodaje.AiMedia;

namespace Rodaje.Module.GenerateMedia.Tests;

public sealed class FalCredentialTests
{
    [Theory]
    [InlineData("  id:secret  ", "id:secret")]
    [InlineData("", null)]
    [InlineData("bad key", null)]
    [InlineData("id:bad\nvalue", null)]
    [InlineData("id:bad\0value", null)]
    public static void AcceptsOnlySingleTokenKeys(string input, string? expected) =>
        Assert.Equal(expected, FalCredential.Normalize(input));

    [Fact]
    public static void RejectsOversizedKeys() =>
        Assert.Null(FalCredential.Normalize(new string('x', FalCredential.MaxLength + 1)));

    [Fact]
    public static void WindowsCredentialCanBeSavedReplacedAndRemoved()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Null(FalCredential.Read());
            return;
        }

        string target = $"RodajeEN/AI-Media/test/{Guid.NewGuid():N}";
        try
        {
            Assert.Null(FalCredential.Read(target));
            FalCredential.Save("fake:first", target);
            Assert.Equal("fake:first", FalCredential.Read(target));
            FalCredential.Save("fake:updated", target);
            Assert.Equal("fake:updated", FalCredential.Read(target));
            FalCredential.Remove(target);
            Assert.Null(FalCredential.Read(target));
        }
        finally
        {
            FalCredential.Remove(target);
        }
    }
}
