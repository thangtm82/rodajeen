using Rodaje.App.Localization;
using Rodaje.App.Views.Export;
using Rodaje.Export.Running;
using Rodaje.Media.Export;

namespace Rodaje.App.Tests.Export;

public sealed class ExportFailureLocalizationTests
{
    [Theory]
    [InlineData("en", "Source frame: 430", "Export frame: 9430", "original media", "Retry")]
    [InlineData("es", "Fotograma de origen: 430", "Fotograma de exportación: 9430", "archivo original", "Reintentar")]
    public void DecoderFailureSeparatesSourceFromExportAndKeepsRawDiagnostic(string language, string source, string output,
        string original, string retry)
    {
        const string raw = "  ffmpeg: decode {0}\r\n[segment] timestamp 1.25; nguyên gốc  ";
        var error = new ExportException(ExportErrorCode.DecodeFailed, raw)
        {
            Culprit = @"C:\Nguồn\Tấm bia bạc {2}.mp4",
            MediaFrame = 430,
            Frame = 9430,
        };
        ExportFailureDisplay view = ExportFailureText.For(new UiText(language), error);
        Assert.Contains(source, view.Message, StringComparison.Ordinal);
        Assert.Contains(output, view.Message, StringComparison.Ordinal);
        Assert.Contains("Tấm bia bạc {2}.mp4", view.Message, StringComparison.Ordinal);
        Assert.Contains(original, view.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(@"C:\Nguồn", view.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("proxy", view.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(raw, view.Message, StringComparison.Ordinal);
        Assert.Equal(raw, view.TechnicalDetails);
        Assert.Equal(error.Culprit, view.SourcePath);
        ExportFailureDisplay other = ExportFailureText.For(new UiText(language),
            new ExportException(ExportErrorCode.DecodeFailed, raw)
            {
                Culprit = @"C:\Bản khác\Tấm bia bạc {2}.mp4",
                MediaFrame = error.MediaFrame,
                Frame = error.Frame,
            });
        Assert.Equal(view.Message, other.Message);
        Assert.NotEqual(view.SourcePath, other.SourcePath);
        Assert.Equal(raw, other.TechnicalDetails);
        Assert.Equal(raw, error.Message);
        Assert.Equal(ExportErrorAction.Retry, view.Action);
        Assert.Equal(retry, view.ActionText);
    }

    [Theory]
    [InlineData("en", "Title font missing", "Use fallback font", "Export without it", "Reported reason:")]
    [InlineData("es", "Falta una fuente de título", "Usar fuente de respaldo", "Exportar sin él", "Motivo indicado:")]
    public void FontFamilyDoesNotDependOnBackendPhrasingAndPackageReferencesRemainExact(string language, string title,
        string fallback, string without, string reason)
    {
        const string family = "Tấm bia bạc {1}";
        const string raw = "engine text: fallback is {fallback}";
        var text = new UiText(language);
        var typed = new ExportException(ExportErrorCode.ContentMissing, raw) { MissingFontFamily = family, Culprit = "diagnostic spelling" };
        ExportException located = ExportErrors.Map(typed, 23);
        Assert.Equal(family, located.MissingFontFamily);
        Assert.Equal(23L, located.Frame);
        var legacy = new ExportException(ExportErrorCode.ContentMissing, raw) { Culprit = $"fuente «{family}»" };
        foreach (ExportException missing in new[] { located, legacy })
        {
            ExportFailureDisplay view = ExportFailureText.For(text, missing);
            Assert.Equal(title, view.Title);
            Assert.Contains(family, view.Message, StringComparison.Ordinal);
            Assert.Equal(fallback, view.ActionText);
            Assert.Equal(ExportErrorAction.ContinueWithout, view.Action);
            Assert.Equal(raw, view.TechnicalDetails);
            Assert.True(missing.CanContinueWithout);
        }

        const string packageReference = "editor-titles@1.2.3/Tấm bia bạc";
        var package = new ExportException(ExportErrorCode.ContentMissing, raw) { Culprit = packageReference };
        ExportFailureDisplay packageView = ExportFailureText.For(text, package);
        Assert.NotEqual(title, packageView.Title);
        Assert.Equal(without, packageView.ActionText);
        Assert.Contains(packageReference, packageView.Message, StringComparison.Ordinal);
        Assert.Null(packageView.SourcePath);

        foreach (ExportErrorCode code in new[] { ExportErrorCode.OutputNotWritable, ExportErrorCode.InvalidSettings })
        {
            ExportFailureDisplay withReason = ExportFailureText.For(text, new ExportException(code, raw));
            Assert.Contains(reason + " " + raw, withReason.Message, StringComparison.Ordinal);
            Assert.Equal(raw, withReason.TechnicalDetails);
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("es")]
    public void EveryKnownOrFutureFailureUsesExistingActionAndSafeFallback(string language)
    {
        var text = new UiText(language);
        ExportErrorCode[] codes = [.. Enum.GetValues<ExportErrorCode>(), (ExportErrorCode)int.MaxValue];
        foreach (ExportErrorCode code in codes)
        {
            var error = new ExportException(code, " ");
            ExportFailureDisplay view = ExportFailureText.For(text, error);
            ExportErrorView prior = ExportErrorText.For(error);
            Assert.Equal(prior.Action, view.Action);
            Assert.Equal(prior.ActionText is null, view.ActionText is null);
            Assert.False(string.IsNullOrWhiteSpace(view.Title));
            Assert.False(string.IsNullOrWhiteSpace(view.Message));
            Assert.Null(view.TechnicalDetails);
        }
    }
}
