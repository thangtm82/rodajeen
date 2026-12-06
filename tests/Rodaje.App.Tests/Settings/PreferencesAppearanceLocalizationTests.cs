using Rodaje.App.Localization;
using Rodaje.App.Services.Format;
using Rodaje.App.Services.Settings;
using Rodaje.App.Tests.Support;
using Rodaje.Core.Timing;

namespace Rodaje.App.Tests.Settings;

[Collection("StillImageDefaults")]
public sealed class PreferencesAppearanceLocalizationTests
{
    [Theory]
    [InlineData("en", "es", "Graphite", "custom", "Orange", "Large", "125%", "23.976", "Vertical · short videos")]
    [InlineData("es", "en", "Grafito", "propio", "Naranja", "Grande", "125 %", "23,976", "Vertical · videos cortos")]
    public void DisplayDoesNotChangeSavedThemeOrVerticalProjectDefaults(
        string language, string otherLanguage, string graphite, string custom, string orange,
        string font, string scale, string fps, string aspect)
    {
        const string name = "Tấm bia {0}";
        var display = new PreferencesAppearanceText(new UiText(language));
        Assert.Equal(graphite, display.Theme(Themes.Graphite));
        Assert.Equal($"{name} ({custom})", display.Theme(Themes.Graphite.Copy(name)));
        Assert.Equal(orange, display.Swatch(0xFFE8833A, "Naranja"));
        Assert.Equal(font, display.TimelineFonts()[(int)TimelineFontSize.Large]);
        Assert.Equal(scale, display.Scales()[^1]);
        Assert.Equal(fps, display.FrameRates()[0]);
        Assert.Equal("9:16 · " + aspect, display.Aspects()[1]);
        Assert.Equal(ProjectFormats.Aspects.Count(a => !a.Custom), display.Aspects().Count);
        Assert.Equal(ProjectFormats.FrameRates.Count, display.FrameRates().Count);
        Assert.Contains("#E8833A", display.AccentAdjusted(0xFFE8833A), StringComparison.Ordinal);

        using var root = new TempDirectory();
        string settingsPath = root.File(SettingsStore.FileName);
        string projectFolder = root.File("Dự án Hà Nội");
        Directory.CreateDirectory(projectFolder);
        var store = new SettingsStore(settingsPath);
        store.Current.UiLanguage = language;
        store.Current.Theme = Themes.GraphiteName;
        store.Current.AccentColor = "#E8833A";
        store.Current.UiScale = Personalization.Scales[^1];
        store.Current.TimelineFontSize = TimelineFontSize.Large;
        store.Current.DefaultProjectAspect = ProjectFormats.Aspects[1].Label;
        store.Current.DefaultProjectShortSide = ProjectFormats.Resolutions[1].ShortSide;
        store.Current.DefaultProjectFrameRate = ProjectFormats.FrameRates[0].Rate;
        store.Current.DefaultProjectFolder = projectFolder;
        Assert.True(store.SaveIfChanged());
        var reopened = new SettingsStore(settingsPath);
        Assert.Null(reopened.LoadIssue());
        Assert.Equal(language, reopened.Current.UiLanguage);
        reopened.Current.UiLanguage = otherLanguage;
        Assert.True(reopened.SaveIfChanged());

        var afterSwitch = new SettingsStore(settingsPath);
        Assert.Null(afterSwitch.LoadIssue());
        var settings = afterSwitch.Current;
        Assert.Equal(otherLanguage, settings.UiLanguage);
        Assert.Equal("Grafito", settings.Theme);
        Assert.Equal("#E8833A", settings.AccentColor);
        Assert.Equal(125, settings.UiScale);
        Assert.Equal(TimelineFontSize.Large, settings.TimelineFontSize);
        Assert.Equal("9:16", settings.DefaultProjectAspect);
        Assert.Equal(new NewProjectFormat(1080, 1920, Rational.Ntsc24), settings.NewProjectFormat);
        Assert.Equal(projectFolder, settings.DefaultProjectFolder);
    }
}
