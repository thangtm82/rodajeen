using System.Text.Json;
using Rodaje.App.Localization;
using Rodaje.App.Services.Shortcuts;
using Rodaje.App.Tests.Support;

namespace Rodaje.App.Tests.Shortcuts;

public class ShortcutNoticeLocalizationTests
{
    [Theory]
    [InlineData("en", "“S” was assigned to “Split at playhead”. The shortcuts were swapped", "Could not read", "Imported shortcuts from", "On Spanish")]
    [InlineData("es", "«S» era de «Cortar en el cursor»: se intercambiaron", "No se pudo leer", "Se importaron los atajos de", "Ctrl+Alt es AltGr")]
    public void LocalizedNotices_DoNotChangeBindingsOrProfileTokens(
        string language, string swapNotice, string readError, string imported, string altGr)
    {
        var text = new UiText(language);
        var registry = new ShortcutRegistry();
        registry.RegisterRange(EditorShortcuts.Catalog);
        var customizer = new ShortcutCustomizer(registry, chord => KeyNames.Display(chord, text, null), text);
        var split = KeyChord.Parse("S");
        var trim = KeyChord.Parse("Q");
        ShortcutChange swap = customizer.Assign(ActionIds.TrimStart, split, replacing: trim);
        Assert.Equal(swapNotice, swap.Message);
        Assert.Equal(ActionIds.TrimStart, registry.FindAction(split));
        Assert.True(customizer.Undo(swap));
        Assert.Equal(ActionIds.Split, registry.FindAction(split));

        ShortcutChange reserved = customizer.Assign(ActionIds.Split, KeyChord.Parse("Alt+F4"));
        Assert.False(reserved.Changed);
        Assert.Equal(text.Get("Shortcuts.Capture.Reserved.CloseWindow"), reserved.Message);

        var ctrlAlt = KeyChord.Parse("Ctrl+Alt+J");
        ShortcutChange change = customizer.Assign(ActionIds.Undo, ctrlAlt);
        Assert.StartsWith(altGr, change.Warning, StringComparison.Ordinal);
        Assert.Contains(BindingSlots.ForKey(registry, ctrlAlt.Key, null, text),
            slot => slot.Modifiers == ctrlAlt.Modifiers && slot.Warning == change.Warning);

        var mouse = new MouseChord(MouseInput.X1, KeyModifiers.Shift);
        ShortcutChange mouseChange = customizer.AssignMouse(MouseContext.Viewer, mouse, ActionIds.Undo);
        Assert.True(mouseChange.Changed);
        Assert.Contains(MouseNames.Display(mouse, text), mouseChange.Message, StringComparison.Ordinal);
        Assert.Contains(MouseNames.Display(MouseContext.Viewer, text), mouseChange.Message, StringComparison.Ordinal);
        Assert.True(customizer.Undo(mouseChange));

        using var dir = new TempDirectory();
        string path = dir.File("perfil.json");
        ShortcutChange missing = customizer.Import(path);
        Assert.False(missing.Changed);
        Assert.StartsWith(readError + " perfil.json:", missing.Message, StringComparison.Ordinal);
        File.WriteAllText(path, "{");
        ShortcutChange invalid = customizer.Import(path);
        Assert.False(invalid.Changed);
        Assert.Equal(text.Format("Shortcuts.Profile.Invalid", "perfil.json"), invalid.Message);
        Assert.Contains(ctrlAlt, registry.GetKeys(ActionIds.Undo));

        File.WriteAllText(path, """
            { "version": 2, "presets": {}, "mouse": { "Rodaje": { "viewer": { "Shift+X1": "edit.undo" } } } }
            """);
        ShortcutChange profile = customizer.Import(path);
        Assert.True(profile.Changed);
        Assert.Equal(imported + " perfil.json", profile.Message);
        Assert.Equal(ActionIds.Undo, registry.Mouse.Get(MouseContext.Viewer, mouse));
        ShortcutStore.Export(registry, path);
        using JsonDocument exported = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal(ActionIds.Undo, exported.RootElement.GetProperty("mouse").GetProperty("Rodaje")
            .GetProperty("viewer").GetProperty("Shift+X1").GetString());
        Assert.True(customizer.Undo(profile));
        Assert.Contains(ctrlAlt, registry.GetKeys(ActionIds.Undo));
    }
}
