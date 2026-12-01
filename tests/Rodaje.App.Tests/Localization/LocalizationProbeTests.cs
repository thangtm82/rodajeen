using Rodaje.App.Localization;

namespace Rodaje.App.Tests.Localization;

public class LocalizationProbeTests
{
    [Theory]
    [InlineData("en", "Localization check", "Checked 3 clips.")]
    [InlineData("es", "Prueba de idioma", "Se revisaron 3 clips.")]
    [InlineData("vi", "Kiểm tra ngôn ngữ", "Đã kiểm tra 3 clip.")]
    public void ProbeAcceptsEmbeddedLocales(string tag, string label, string message)
    {
        AppOptions options = AppOptions.Parse(["--i18n-probe", "--i18n-probe-save", tag]);
        Assert.True(options.LocalizationProbe);
        Assert.True(options.StartupProbe);
        Assert.Equal(tag, options.LocalizationProbeSave);

        var text = new ProbeText(options.LocalizationProbeSave);
        Assert.Equal(tag, text.Language);
        Assert.Equal(label, text.Get("label"));
        Assert.Equal(message, text.ClipCount(3));
        Assert.Equal("English fallback", text.Get("fallback"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("fr")]
    public void ProbeFallsBackToEnglish(string? tag)
    {
        Assert.Equal("en", new ProbeText(tag).Language);
    }

    [Fact]
    public void ProbeRejectsUnknownSaveLocale()
    {
        Assert.Throws<ArgumentException>(() => AppOptions.Parse(["--i18n-probe", "--i18n-probe-save", "fr"]));
    }
}
