using Rodaje.App.Localization;
using Rodaje.App.Services.Settings;
using Rodaje.App.Services.Shortcuts;
using Rodaje.App.Tests.Support;
using Rodaje.Core.Timing;

namespace Rodaje.App.Tests.Settings;

[Collection("StillImageDefaults")]
public sealed class PersonalProfileLocalizationTests
{
    [Theory]
    [InlineData("en", "Couldn’t read", "newer version")]
    [InlineData("es", "No se pudo leer", "versión más nueva")]
    public void ImportIssuesPreserveTheUnicodeFileNameAndDoNotChangeTheDraft(string locale, string read, string invalid)
    {
        var ui = new PersonalProfileText(new UiText(locale));
        using var temp = new TempDirectory();
        const string name = "Hồ sơ {0}.rodaje-perfil";
        string path = temp.File(name);
        var draft = new PersonalizationDraft(new AppSettings { UiLanguage = locale, UiScale = 125 }, new ShortcutRegistry());
        var themes = new ThemeStore(temp.Path);
        var missing = Assert.IsType<ProfileImportIssue>(draft.ImportWithIssue(path, themes));
        Assert.Equal(ProfileImportReason.Unreadable, missing.Reason);
        Assert.Contains(read, ui.ImportIssue(missing), StringComparison.Ordinal);
        Assert.Contains(name, ui.ImportIssue(missing), StringComparison.Ordinal);
        Assert.Contains(Assert.IsType<string>(missing.Detail), ui.ImportIssue(missing), StringComparison.Ordinal);

        File.WriteAllText(path, """{"version":999}""");
        var bad = Assert.IsType<ProfileImportIssue>(draft.ImportWithIssue(path, themes));
        Assert.Equal(ProfileImportReason.Invalid, bad.Reason);
        Assert.Contains(name, ui.ImportIssue(bad), StringComparison.Ordinal);
        Assert.Contains(invalid, ui.ImportIssue(bad), StringComparison.Ordinal);
        Assert.False(draft.HasProfileChanges);
        Assert.Equal(125, draft.Settings.UiScale);
        Assert.Equal(locale, draft.Settings.UiLanguage);
        Assert.Empty(themes.Own);
    }

    [Theory]
    [InlineData("en", "es")]
    [InlineData("es", "en")]
    public void ProfileFileIsIdenticalAcrossLocalesAndResetDoesNotDeleteThemes(string sourceLocale, string targetLocale)
    {
        using var temp = new TempDirectory();
        var themes = new ThemeStore(temp.Path);
        var own = Themes.Graphite.Copy("Tấm bia {1}");
        themes.Save(own);
        var registry = new ShortcutRegistry();
        var source = new AppSettings
        {
            Theme = own.Name, UiLanguage = sourceLocale, UiScale = 125, DefaultProjectAspect = "9:16",
            DefaultProjectFrameRate = Rational.Ntsc24, DefaultProjectFolder = temp.File("Dự án"),
        };
        string json = PersonalProfile.Serialize(source, registry, own);
        source.UiLanguage = targetLocale;
        Assert.Equal(json, PersonalProfile.Serialize(source, registry, own));

        string path = temp.File("Hồ sơ.rodaje-perfil");
        File.WriteAllText(path, json);
        var live = new AppSettings { UiLanguage = targetLocale, Theme = Themes.LightName };
        var draft = new PersonalizationDraft(live, registry);
        Assert.Null(draft.ImportWithIssue(path, themes));
        Assert.Equal(Themes.LightName, live.Theme);
        Assert.Equal(own.Name, draft.Settings.Theme);
        Assert.Equal(new NewProjectFormat(1080, 1920, Rational.Ntsc24), draft.Settings.NewProjectFormat);
        Assert.Equal(source.DefaultProjectFolder, draft.Settings.DefaultProjectFolder);
        draft.Commit(live, registry);
        Assert.Equal(own.Name, live.Theme);
        Assert.Equal(targetLocale, live.UiLanguage);

        draft.ResetAll();
        Assert.Equal(own.Name, live.Theme);
        draft.Commit(live, registry);
        draft.CommitThemes(themes);
        Assert.Equal(Themes.GraphiteName, live.Theme);
        Assert.Equal(targetLocale, live.UiLanguage);
        Assert.True(File.Exists(temp.File(Themes.FileName(own.Name))));
    }
}
