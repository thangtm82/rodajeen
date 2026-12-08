using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Tests.Support;
using Rodaje.App.Views.Player;
using Rodaje.Core.Model;
using Rodaje.Core.Serialization;
using Rodaje.Media;

namespace Rodaje.App.Tests.Localization;

public sealed class MainScreenLocalizationTests
{
    [Theory]
    [InlineData("en", "Untitled")]
    [InlineData("es", "Sin título")]
    public void LocalizesThePlaceholderWithoutRenamingAnExistingProject(string locale, string untitled) => UiThread.Run(async () =>
    {
        using var dir = new TempDirectory();
        var session = new EditorSession(new FakePlayback(), new FakeProber(), new FakeDialogs(), new SequentialIdGenerator())
        {
            ProjectUiText = new UiText(locale),
        };
        Assert.Equal(EditorSession.UntitledName, session.ProjectName);
        Assert.Equal(untitled, session.ProjectDisplayName);

        // An existing user's literal title must not be translated just because it matches the default.
        string path = Path.Combine(dir.Path, "Tấm bia bạc.rodaje");
        ProjectSerializer.Save(session.Project, path);
        Assert.True(await session.OpenProjectAsync(path));
        Assert.Equal(EditorSession.UntitledName, session.ProjectDisplayName);

        Assert.True(await session.NewProjectAsync());
        Assert.Equal(untitled, session.ProjectDisplayName);
        Assert.Equal(EditorSession.UntitledName, session.Project.Name);
    });

    [Theory]
    [InlineData("en", "The required FFmpeg libraries are missing or incompatible.")]
    [InlineData("es", "Faltan las bibliotecas de FFmpeg requeridas o no son compatibles.")]
    public void ViewerUsesTheTypedFfmpegFailureAndPreservesTheRawDiagnostic(string locale, string message)
    {
        var text = new UiText(locale);
        const string raw = @"No se encontró avutil-61 en D:\Tấm bia bạc";
        PlayerFailure failure = PlayerFailure.From(new FfmpegNotFoundException(raw));
        Assert.True(failure.FfmpegUnavailable);
        string windows = failure.Status(text, windows: true);
        Assert.StartsWith("Error: " + message, windows, StringComparison.Ordinal);
        Assert.Contains(@"build\preparar-entorno.ps1 -SoloFFmpeg", windows, StringComparison.Ordinal);
        Assert.DoesNotContain(raw, windows, StringComparison.Ordinal);
        string linux = failure.Status(text, windows: false);
        Assert.StartsWith("Error: " + message, linux, StringComparison.Ordinal);
        Assert.DoesNotContain("powershell", linux, StringComparison.Ordinal);
        Assert.Equal(raw + " (FfmpegNotFoundException)", failure.Diagnostic);

        PlayerFailure unrelated = PlayerFailure.From(new InvalidOperationException(raw));
        Assert.False(unrelated.FfmpegUnavailable);
        Assert.Equal("Error: " + raw + " (InvalidOperationException)", unrelated.Status(text, windows: true));
    }
}
