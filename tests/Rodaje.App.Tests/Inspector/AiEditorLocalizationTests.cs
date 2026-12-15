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
        Assert.Equal("Ollama model", english.Get("AiEditor.Settings.Model"));
        Assert.Equal("Modelo de Ollama", spanish.Get("AiEditor.Settings.Model"));
        Assert.Equal("Ollama · http://127.0.0.1:11434", english.Get("AiEditor.Settings.Endpoint"));
        Assert.Equal("Ollama · http://127.0.0.1:11434", spanish.Get("AiEditor.Settings.Endpoint"));
    }
}
