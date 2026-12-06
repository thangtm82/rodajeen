using System.Xml.Linq;
using Rodaje.App.Localization;
using Rodaje.App.Services.Settings;
using Rodaje.App.Services.Shortcuts;
using Rodaje.App.Tests.Support;
using Rodaje.App.Views.Player.Logic;
using Rodaje.Render.Scopes;

namespace Rodaje.App.Tests.Localization;

[Collection("StillImageDefaults")]
public sealed class ScopeDisplayLocalizationTests
{
    [Theory]
    [InlineData("en", "Before", "After", "RGB parade", "Close video scopes", "Safe zones")]
    [InlineData("es", "Antes", "Después", "Desfile RGB", "Cerrar los monitores", "Zonas seguras")]
    public void ViewerCaptionsAndShortcutAreLocalizedWithoutChangingSavedScope(
        string language, string before, string after, string parade, string close, string safeZones)
    {
        var ui = new UiText(language);
        var text = new ScopeDisplayText(ui);
        Assert.Equal(before, ui.Get("Viewer.CompareBefore"));
        Assert.Equal(after, ui.Get("Viewer.CompareAfter"));
        Assert.Equal(parade, text.Name(ScopeKind.Parade));
        Assert.Equal(close, text.Close);
        Assert.Equal(text.Caption(ScopeKind.Waveform), text.Caption((ScopeKind)999));
        foreach (ScopeKind kind in Enum.GetValues<ScopeKind>())
        {
            Assert.False(string.IsNullOrWhiteSpace(text.Label(kind)));
            Assert.False(string.IsNullOrWhiteSpace(text.Name(kind)));
            Assert.False(string.IsNullOrWhiteSpace(text.Tip(kind)));
            Assert.False(string.IsNullOrWhiteSpace(text.Caption(kind)));
        }

        var action = Assert.Single(PlayerShortcuts.Catalog, action => action.Id == "view.safeAreas");
        Assert.Equal(safeZones, ShortcutDisplay.Describe(action, ui).Label);
        Assert.Empty(action.DefaultKeys(ShortcutPreset.Rodaje));

        using var temp = new TempDirectory();
        string path = temp.File(SettingsStore.FileName);
        var saved = new SettingsStore(path);
        saved.Current.Scope = ScopeKind.Vectorscope.ToString();
        saved.Current.UiLanguage = language;
        Assert.True(saved.SaveIfChanged());
        var reopened = new SettingsStore(path);
        Assert.Null(reopened.LoadIssue());
        Assert.Equal("Vectorscope", reopened.Current.Scope);
        Assert.Equal(ScopeKind.Vectorscope, Enum.Parse<ScopeKind>(reopened.Current.Scope!));
    }

    [Fact]
    public void ScopeToggleTagsStillMatchTheOrderedRendererKinds()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Rodaje.slnx")))
        {
            root = root.Parent;
        }

        string path = Path.Combine(Assert.IsType<DirectoryInfo>(root).FullName, "src", "Rodaje.App", "Views", "Player", "ScopesPanel.xaml");
        XNamespace ui = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        var tags = XDocument.Load(path).Descendants(ui + "ToggleButton").Where(e => (string?)e.Attribute("Click") == "OnKindClick")
            .Select(e => (string?)e.Attribute("Tag"));
        Assert.Equal(Enum.GetNames<ScopeKind>(), tags);
    }
}
