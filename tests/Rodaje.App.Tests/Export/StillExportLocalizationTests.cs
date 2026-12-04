using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Settings;
using Rodaje.App.Tests.Support;
using Rodaje.App.Views.Export;
using Rodaje.App.Views.Export.Logic;
using Rodaje.Core.Timing;
using Rodaje.Export.Still;
using Rodaje.Media.Export;

namespace Rodaje.App.Tests.Export;

public sealed class StillExportLocalizationTests
{
    [Theory]
    [InlineData("en", "Exporting frame…", "Frame exported", "Could not decode the frame", "original file", "A font is missing", "Export without it")]
    [InlineData("es", "Exportando fotograma…", "Fotograma exportado", "No se pudo decodificar el fotograma", "archivo original", "Falta una fuente", "Exportar sin él")]
    public async Task DisplayDoesNotChangeTheRequestedFramePathOrErrorActions(string language, string progress, string success,
        string decode, string original, string font, string continueWithout)
    {
        using var folder = new TempDirectory();
        var text = new UiText(language);
        var project = ExportTestData.Project();
        var position = Time.FromFrames(1234, Rational.Ntsc30);
        string exportPath = folder.File("Tấm bia bạc {0}.jpg");
        var request = new StillRequest(project, "sec", position, exportPath, new StillSettings { Format = StillFormat.Jpeg })
        {
            ProjectDirectory = folder.Path,
        };
        var notes = new List<EditorNotification>();
        using var flow = new StillExportFlow(() => request, (r, _) =>
        {
            Assert.Same(request, r);
            return Task.FromResult(new StillResult(r.OutputPath, 0, 1234, 1920, 1080));
        }, notes.Add, text);

        await flow.StartAsync(null);

        Assert.Equal([progress, success], notes.Select(n => n.Title));
        string message = notes[^1].Message!;
        Assert.Contains(exportPath, message, StringComparison.Ordinal);
        Assert.Contains("1234", message, StringComparison.Ordinal);
        Assert.Contains("1920×1080", message, StringComparison.Ordinal);
        Assert.Equal(StillFormat.Jpeg, StillSettings.FormatFor(exportPath));
        Assert.Equal("wrong.bmp.png", StillSettings.WithExtension("wrong.bmp", StillFormat.Png));

        const string raw = "ffmpeg: Tấm bia bạc {9}";
        var failure = new ExportException(ExportErrorCode.DecodeFailed, raw) { Culprit = exportPath, Frame = 15, MediaFrame = 96 };
        ExportErrorView shown = StillExportText.Error(text, failure);
        Assert.Equal(decode, shown.Title);
        Assert.Equal(ExportErrorAction.Retry, shown.Action);
        Assert.Contains(original, shown.Message, StringComparison.Ordinal);
        Assert.Contains(Path.GetFileName(exportPath), shown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(folder.Path, shown.Message, StringComparison.Ordinal);
        Assert.Contains(": 96", shown.Message, StringComparison.Ordinal);
        Assert.Contains(": 15", shown.Message, StringComparison.Ordinal);
        Assert.EndsWith(raw, shown.Message, StringComparison.Ordinal);

        var missingFont = new ExportException(ExportErrorCode.ContentMissing, raw) { Culprit = "fuente «Tấm bia bạc»" };
        shown = StillExportText.Error(text, missingFont);
        Assert.Equal(font, shown.Title);
        Assert.Equal(ExportErrorAction.ContinueWithout, shown.Action);
        Assert.Equal(continueWithout, shown.ActionText);
        Assert.EndsWith(raw, shown.Message, StringComparison.Ordinal);

        var preferences = new AppSettings();
        string captureFolder = StillCaptureNaming.ResolveCaptureFolder(preferences, folder.File("Video.rodaje"));
        Assert.Equal(folder.File("Capturas"), captureFolder);
        string name = StillCaptureNaming.FormatFileName("Tấm bia bạc {0}", position, Rational.Ntsc30);
        Assert.Equal("Tấm bia bạc {0}_00-00-41-04.png", name);
        Assert.Contains("Capturas", StillExportText.Format(text, "CaptureFolderHint", StillCaptureNaming.DefaultSubfolder), StringComparison.Ordinal);
    }
}
