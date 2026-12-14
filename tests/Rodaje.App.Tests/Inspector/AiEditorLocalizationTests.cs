using Rodaje.App.Localization;

namespace Rodaje.App.Tests.Inspector;

public sealed class AiEditorLocalizationTests
{
    [Fact]
    public void AiEditorMenuAndDialogHaveEnglishAndSpanishCatalogEntries()
    {
        var english = new UiText("en");
        var spanish = new UiText("es");

        Assert.Equal("AiEditor…", english.Get("Shell.Menu.Node.AiEditorMenuItem"));
        Assert.Equal("AiEditor…", spanish.Get("Shell.Menu.Node.AiEditorMenuItem"));
        Assert.Equal("AiEditor", english.Get("AiEditor.Title"));
        Assert.Equal("AiEditor", spanish.Get("AiEditor.Title"));
    }
}
