using System.Text;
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

        var text = new UiText(options.LocalizationProbeSave);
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
        Assert.Equal("en", new UiText(tag).Language);
    }

    [Fact]
    public void ProbeRejectsUnknownSaveLocale()
    {
        Assert.Throws<ArgumentException>(() => AppOptions.Parse(["--i18n-probe", "--i18n-probe-save", "fr"]));
    }
    [Theory]
    [InlineData(null, "en")]
    [InlineData("fr", "en")]
    [InlineData("vi", "en")]
    [InlineData("es", "es")]
    public void PreferenceUsesOnlyReleasedLocales(string? saved, string expected)
    {
        Assert.Equal(expected, UiText.PreferenceLanguage(saved));
    }

    [Fact]
    public void ReleasedCatalogsHaveMatchingKeysAndPlaceholderArity()
    {
        var english = new UiText("en");
        var spanish = new UiText("es");
        Assert.Equal(english.Keys.Order(StringComparer.Ordinal), spanish.Keys.Append("fallback").Order(StringComparer.Ordinal));
        foreach (string key in english.Keys.Where(key => key != "fallback"))
        {
            string englishText = english.Raw(key);
            string spanishText = spanish.Raw(key);
            Assert.False(string.IsNullOrWhiteSpace(englishText));
            Assert.False(string.IsNullOrWhiteSpace(spanishText));
            Assert.Equal(CompositeFormat.Parse(englishText).MinimumArgumentCount, CompositeFormat.Parse(spanishText).MinimumArgumentCount);
        }
    }

    [Theory]
    [InlineData("en", "2 of 63 actions", "No actions match “xyz”.")]
    [InlineData("es", "2 de 63 acciones", "Ninguna acción coincide con «xyz».")]
    public void ShortcutSearchFeedbackUsesTheDisplayLanguage(string tag, string count, string noMatches)
    {
        var text = new UiText(tag);
        Assert.Equal(count, text.Format("Shortcuts.Controls.CountFiltered", 2, 63));
        Assert.StartsWith(noMatches, text.Format("Shortcuts.Controls.NoSearchMatches", "xyz"), StringComparison.Ordinal);
    }

    [Fact]
    public void PseudoLocalePreservesPlaceholdersAndExtendsLabels()
    {
        var pseudo = new UiText("qps-ploc");
        var english = new UiText("en");
        Assert.Contains("disk/path", pseudo.Format("Settings.DamagedMoved", "disk/path"), StringComparison.Ordinal);
        Assert.True(pseudo.Get("Preferences.Language").Length > english.Get("Preferences.Language").Length);
        Assert.NotEqual(english.Get("Preferences.Language"), pseudo.Get("Preferences.Language"));
    }

}
