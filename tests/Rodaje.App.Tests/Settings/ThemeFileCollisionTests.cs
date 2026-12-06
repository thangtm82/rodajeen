using Rodaje.App.Services.Settings;
using Rodaje.App.Services.Shortcuts;
using Rodaje.App.Tests.Support;

namespace Rodaje.App.Tests.Settings;

[Collection("StillImageDefaults")]
public sealed class ThemeFileCollisionTests
{
    // Windows-only characters are mapped by the platform. Reserved device names give the same
    // collision on all platforms, so the risky storage behavior is also exercised outside Windows CI.
    private static (string Name, string CollidingName) Names => OperatingSystem.IsWindows()
        ? ("Đêm:ấm", "Đêm_ấm")
        : ("nul", "_nul");

    [Fact]
    public void SaveReloadUpdateAndDeleteKeepCollidingPalettesSeparate()
    {
        (string first, string second) = Names;
        Assert.Equal(Themes.FileName(first), Themes.FileName(second), ignoreCase: true);
        using var temp = new TempDirectory();
        var store = new ThemeStore(temp.Path);
        store.Save(Palette(first, 0xFFFFFFFF));
        store.Save(Palette(second, 0xFFAABBCC));
        Assert.Equal(2, Directory.GetFiles(temp.Path).Length);
        Assert.Empty(store.Load());
        Assert.Equal("#FFFFFF", Assert.IsType<ThemeDefinition>(store.Find(first)).Colors["TextBrush"]);
        Assert.Equal("#AABBCC", Assert.IsType<ThemeDefinition>(store.Find(second)).Colors["TextBrush"]);

        store.Save(Palette(second, 0xFF987654));
        Assert.Empty(store.Load());
        Assert.Equal("#987654", Assert.IsType<ThemeDefinition>(store.Find(second)).Colors["TextBrush"]);
        Assert.True(store.Delete(first));
        Assert.Empty(store.Load());
        Assert.Equal(second, Assert.Single(store.Own).Name);
        Assert.Equal("#987654", Assert.IsType<ThemeDefinition>(store.Find(second)).Colors["TextBrush"]);

        // A newly saved theme may reclaim the free legacy path. That must not reassign the
        // other palette's file just because the two display names sanitize alike.
        store.Save(Palette(first, 0xFF112233));
        Assert.True(store.Delete(second));
        Assert.Empty(store.Load());
        Assert.Equal(first, Assert.Single(store.Own).Name);
        Assert.Equal("#112233", Assert.IsType<ThemeDefinition>(store.Find(first)).Colors["TextBrush"]);
    }

    [Fact]
    public void RenameAndSeparateThemeImportKeepBothPalettes()
    {
        (string first, string second) = Names;
        using var temp = new TempDirectory();
        var store = new ThemeStore(temp.Path);
        store.Save(Palette(first, 0xFFFFFFFF));
        store.Save(Palette("Đổi tên", 0xFFAABBCC));
        var draft = new PersonalizationDraft(new AppSettings(), new ShortcutRegistry());
        draft.RenameTheme(store.Find("Đổi tên")!, second);
        Assert.True(File.Exists(temp.File(Themes.FileName("Đổi tên"))));
        draft.CommitThemes(store);
        Assert.Empty(store.Load());
        Assert.Null(store.Find("Đổi tên"));
        Assert.Equal("#FFFFFF", Assert.IsType<ThemeDefinition>(store.Find(first)).Colors["TextBrush"]);
        Assert.Equal("#AABBCC", Assert.IsType<ThemeDefinition>(store.Find(second)).Colors["TextBrush"]);

        Assert.True(store.Delete(second));
        var imported = Themes.Parse(Themes.Serialize(Palette(second, 0xFF112233)))!;
        imported.Name = store.FreeName(imported.Name);
        Assert.Equal(second, imported.Name);
        store.Own.Add(imported);
        draft.CommitThemes(store);
        Assert.Empty(store.Load());
        Assert.Equal(2, store.Own.Count);
        Assert.Equal("#FFFFFF", Assert.IsType<ThemeDefinition>(store.Find(first)).Colors["TextBrush"]);
        Assert.Equal("#112233", Assert.IsType<ThemeDefinition>(store.Find(second)).Colors["TextBrush"]);
    }

    [Fact]
    public void ImportingAProfileDoesNotReplaceAnotherThemeOrTheSameNameOverride()
    {
        (string incoming, string existing) = Names;
        using var temp = new TempDirectory();
        string path = temp.File("Hồ sơ riêng.rodaje-perfil");
        var store = new ThemeStore(temp.Path);
        var registry = new ShortcutRegistry();
        var live = new AppSettings();
        store.Save(Palette(existing, 0xFFFFFFFF));
        File.WriteAllText(path, PersonalProfile.Serialize(new AppSettings { Theme = incoming }, registry, Palette(incoming, 0xFFAABBCC)));

        var draft = new PersonalizationDraft(live, registry);
        Assert.Null(draft.ImportWithIssue(path, store));
        Assert.Equal(incoming, draft.Settings.Theme);
        draft.Commit(live, registry);
        draft.CommitThemes(store);
        Assert.Empty(store.Load());
        Assert.Equal(incoming, live.Theme);
        Assert.Equal("#AABBCC", Assert.IsType<ThemeDefinition>(store.Find(incoming)).Colors["TextBrush"]);
        Assert.Equal("#FFFFFF", Assert.IsType<ThemeDefinition>(store.Find(existing)).Colors["TextBrush"]);

        File.WriteAllText(path, PersonalProfile.Serialize(new AppSettings { Theme = existing }, registry, Palette(existing, 0xFF112233)));
        draft = new PersonalizationDraft(live, registry);
        Assert.Null(draft.ImportWithIssue(path, store));
        draft.Commit(live, registry);
        draft.CommitThemes(store);
        Assert.Empty(store.Load());
        Assert.Equal(existing, live.Theme);
        Assert.Equal("#FFFFFF", Assert.IsType<ThemeDefinition>(store.Find(existing)).Colors["TextBrush"]);
    }

    [Fact]
    public void SaveAndDeleteLeaveAnUnownedFileAtTheLegacyPathAlone()
    {
        using var temp = new TempDirectory();
        const string name = "Tấm bia";
        string path = temp.File(Themes.FileName(name));
        File.WriteAllText(path, "not a readable theme");
        var store = new ThemeStore(temp.Path);
        store.Save(Palette(name, 0xFFFFFFFF));
        Assert.Equal("not a readable theme", File.ReadAllText(path));
        Assert.Single(store.Load());
        Assert.Equal(name, Assert.Single(store.Own).Name);
        Assert.True(store.Delete(name));
        Assert.Equal("not a readable theme", File.ReadAllText(path));
        Assert.Empty(store.Own);
    }

    private static ThemeDefinition Palette(string name, uint text)
    {
        ThemeDefinition theme = Themes.Graphite.Copy(name);
        theme.Set("TextBrush", text);
        return theme;
    }
}
