using Rodaje.App.Localization;
using Rodaje.App.Services.Settings;
using Rodaje.App.Services.Shortcuts;
using Rodaje.App.Tests.Support;

namespace Rodaje.App.Tests.Settings;

public sealed class ThemeEditorLocalizationTests
{
    [Theory]
    [InlineData("en", "Window", "“Primary text” on “Panels”: 1.0:1 (minimum 4.5:1)")]
    [InlineData("es", "Ventana", "«Texto principal» sobre «Paneles»: 1,0:1 (mínimo 4,5:1)")]
    public void ContrastUsesTheSameBrushesAndThresholdsInBothLanguages(string locale, string heading, string pair)
    {
        var display = new ThemeEditorText(new UiText(locale));
        Assert.Equal(heading, display.Group("BackgroundBrush", "Ventana"));
        Assert.Equal(display.Get("ContrastOk"), display.Contrast(Themes.Graphite));
        var theme = Themes.Graphite.Copy("Tấm bia {0}");
        theme.Set("TextBrush", theme.Color("PanelBrush"));
        string before = Themes.Serialize(theme);
        Assert.Contains(pair, display.Contrast(theme), StringComparison.Ordinal);
        Assert.Contains("«Texto principal» sobre «Paneles»: 1,0:1 (mínimo 4,5:1)", Themes.ContrastWarnings(theme));
        Assert.Equal(before, Themes.Serialize(theme));
        Assert.Equal("#1D1D1D", theme.Colors["TextBrush"]);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("es")]
    public void UnicodeThemeRenameAndDeleteStillWaitForSave(string locale)
    {
        const string name = "Tấm bia {0}";
        const string renamed = "Bạc {1}";
        var display = new ThemeEditorText(new UiText(locale));
        using var temp = new TempDirectory();
        var store = new ThemeStore(temp.Path);
        var original = Themes.Graphite.Copy(name);
        original.Set("TextBrush", 0xFFFFFFFF);
        store.Save(original);
        string path = temp.File(Themes.FileName(name));
        Assert.Contains(name, display.Format("DeleteConfirm", name), StringComparison.Ordinal);
        Assert.Contains(path, display.Format("Exported", path), StringComparison.Ordinal);

        var draft = new PersonalizationDraft(new AppSettings(), new ShortcutRegistry());
        draft.RenameTheme(store.Find(name)!, renamed);
        Assert.True(File.Exists(path));
        Assert.False(File.Exists(temp.File(Themes.FileName(renamed))));
        Assert.Empty(store.Load()); // Cancel.
        Assert.NotNull(store.Find(name));
        Assert.Null(store.Find(renamed));

        draft = new PersonalizationDraft(new AppSettings(), new ShortcutRegistry());
        draft.RenameTheme(store.Find(name)!, renamed);
        draft.CommitThemes(store);
        Assert.False(File.Exists(path));
        string newPath = temp.File(Themes.FileName(renamed));
        var reread = Themes.Parse(File.ReadAllText(newPath))!;
        Assert.Equal(renamed, reread.Name);
        Assert.Equal("#FFFFFF", reread.Colors["TextBrush"]);
        Assert.Equal(Themes.CurrentVersion, reread.Version);

        draft.DeleteTheme(store, renamed);
        Assert.True(File.Exists(newPath));
        draft.CommitThemes(store);
        Assert.False(File.Exists(newPath));
    }
}
