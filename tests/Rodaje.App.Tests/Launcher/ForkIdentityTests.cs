using System.Buffers.Binary;
using Rodaje.App.Localization;
using Rodaje.Launcher;

namespace Rodaje.App.Tests.Launcher;

public sealed class ForkIdentityTests
{
    [Theory]
    [InlineData(0x0409, false)]
    [InlineData(0x042a, false)]
    [InlineData(0x040a, true)]
    [InlineData(0x080a, true)]
    [InlineData(0x2c0a, true)]
    [InlineData(0, false)]
    public void EarlyLauncherErrorsUseWindowsLanguageAndKeepTechnicalDetails(int lang, bool spanish)
    {
        const string editor = @"C:\Dự án Ñ\app\Rodaje.exe";
        Assert.Equal(spanish, LauncherText.IsSpanish((ushort)lang));
        Assert.Equal("RodajeEN", LauncherText.Product);
        string missing = LauncherText.MissingEditor(editor, (ushort)lang);
        Assert.StartsWith(spanish ? "No se encuentra " : "Could not find ", missing, StringComparison.Ordinal);
        Assert.Contains(editor, missing, StringComparison.Ordinal);
        Assert.Contains(spanish ? "extraer el archivo completo" : "Extract the entire", missing, StringComparison.Ordinal);
        Assert.Contains("RodajeEN", missing, StringComparison.Ordinal);
        string error = LauncherText.LaunchFailed(editor, 193, (ushort)lang);
        Assert.Contains(editor, error, StringComparison.Ordinal);
        Assert.EndsWith(spanish ? "(error de Windows 193)." : "(Windows error 193).", error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("en", "About RodajeEN", "Video editor · version 1.0.5")]
    [InlineData("es", "Acerca de RodajeEN", "Editor de video · versión 1.0.5")]
    public void AboutNamesTheForkAndFormatsTheBuildVersion(string language, string title, string version)
    {
        var ui = new UiText(language);
        Assert.Equal(title, ui.Get("Shell.About"));
        Assert.StartsWith(title, ui.Get("Shell.Menu.Node.ShellMenuAbout"), StringComparison.Ordinal);
        Assert.Equal(version, ui.Format("Shell.About.Version", "1.0.5"));
    }

    [Theory]
    [InlineData("rodaje.ico")]
    [InlineData("rodaje-proyecto.ico")]
    public void ForkIconIsSeparateAndContainsAllPngSizes(string file)
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Rodaje.slnx")))
            root = root.Parent;
        Assert.NotNull(root);

        byte[] fork = File.ReadAllBytes(Path.Combine(root.FullName, "assets", "rodajeen", file));
        byte[] upstream = File.ReadAllBytes(Path.Combine(root.FullName, "assets", "marca", file));
        Assert.False(fork.AsSpan().SequenceEqual(upstream));
        Assert.Equal(0, BinaryPrimitives.ReadUInt16LittleEndian(fork));
        Assert.Equal(1, BinaryPrimitives.ReadUInt16LittleEndian(fork.AsSpan(2)));
        byte[] sizes = [16, 20, 24, 32, 40, 48, 64, 128, 0];
        Assert.Equal(sizes.Length, BinaryPrimitives.ReadUInt16LittleEndian(fork.AsSpan(4)));
        for (int i = 0; i < sizes.Length; i++)
        {
            ReadOnlySpan<byte> entry = fork.AsSpan(6 + i * 16, 16);
            Assert.Equal(sizes[i], entry[0]);
            Assert.Equal(sizes[i], entry[1]);
            int length = BinaryPrimitives.ReadInt32LittleEndian(entry[8..]);
            int offset = BinaryPrimitives.ReadInt32LittleEndian(entry[12..]);
            ReadOnlySpan<byte> png = fork.AsSpan(offset, length);
            Assert.True(png[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }));
            int dimension = sizes[i] == 0 ? 256 : sizes[i];
            Assert.Equal(dimension, BinaryPrimitives.ReadInt32BigEndian(png[16..]));
            Assert.Equal(dimension, BinaryPrimitives.ReadInt32BigEndian(png[20..]));
        }
    }
}
