using Rodaje.App.Localization;
using Rodaje.App.Services.Settings;
using Rodaje.App.Services.Shortcuts;
using Rodaje.App.Tests.Support;
using Rodaje.App.Views.Inspector;

namespace Rodaje.App.Tests.Settings;

public sealed class WorkspaceLocalizationTests
{
    [Theory]
    [InlineData("en", "Editing", "Workspace: Editing", "Filters", "Find “Bố cục {0}” under View › Workspace.")]
    [InlineData("es", "Edición", "Espacio de trabajo «Edición»", "Filtros", "«Bố cục {0}» está en Ver › Espacio de trabajo.")]
    public void LocaleOnlyChangesDisplayAndPreservesWorkspaceAcrossSettingsAndProfile(
        string language, string editing, string shortcutLabel, string filterTab, string savedNotice)
    {
        const string custom = "Bố cục {0}";
        var text = new UiText(language);
        using var dir = new TempDirectory();
        string path = dir.File(SettingsStore.FileName);
        var store = new SettingsStore(path);
        store.Current.UiLanguage = language;

        WorkspaceProfile factory = WorkspaceProfiles.Find(store.Current, WorkspaceProfiles.EditingId)!;
        Assert.Equal(editing, WorkspaceDisplay.Name(factory, text));
        Assert.Equal("Edición", factory.Name);
        Assert.Equal("Propiedades", factory.InspectorTab);

        var shortcuts = new ShortcutRegistry();
        shortcuts.RegisterRange(ShellShortcuts.Catalog);
        string actionId = ShellShortcuts.Workspace(factory);
        Assert.Equal("view.workspace.edicion", actionId);
        ShortcutAction action = shortcuts.Find(actionId)!;
        Assert.Equal(shortcutLabel, ShortcutDisplay.Describe(action, text).Label);
        KeyChord key = KeyChord.Parse("Ctrl+Alt+7");
        shortcuts.Rebind(actionId, key);

        WorkspaceProfile color = WorkspaceProfiles.Find(store.Current, "fabrica.color")!;
        WorkspaceProfiles.Apply(store.Current, color);
        Assert.Equal(filterTab, InspectorTabText.Display(text, "Filters"));
        Assert.Equal(InspectorTabText.WorkspaceName("Filters"), color.InspectorTab);
        WorkspaceProfile saved = WorkspaceProfiles.SaveCurrent(store.Current, custom, color);
        Assert.Equal(custom, WorkspaceDisplay.Name(saved, text));
        Assert.Equal("Edición", WorkspaceDisplay.Name(new WorkspaceProfile { Id = "propio.fake", Name = "Edición" }, text));
        Assert.Equal(savedNotice, WorkspaceDisplay.Format(text, "SavedBody", saved.Name));
        Assert.Contains(custom, WorkspaceDisplay.Format(text, "RemoveBody", saved.Name), StringComparison.Ordinal);
        Assert.True(store.SaveIfChanged());

        var reloaded = new SettingsStore(path);
        Assert.Null(reloaded.LoadIssue());
        Assert.Equal(language, reloaded.Current.UiLanguage);
        WorkspaceProfile local = Assert.Single(reloaded.Current.Workspaces);
        Assert.Equal(saved.Id, reloaded.Current.Workspace);
        Assert.Equal(custom, local.Name);
        Assert.Equal("Filtros", local.InspectorTab);
        Assert.Equal(["Texto", "Velocidad", "Seguimiento", "Dinámica"], local.HiddenInspectorTabs);
        Assert.Equal(480, local.InspectorWidth);
        Assert.Equal(TimelineProportion.MoreViewer, local.TimelineShare);

        string wire = PersonalProfile.Serialize(reloaded.Current, shortcuts, null);
        var receiver = new AppSettings { UiLanguage = language == "en" ? "es" : "en" };
        var receiverShortcuts = new ShortcutRegistry();
        receiverShortcuts.RegisterRange(ShellShortcuts.Catalog);
        Assert.True(PersonalProfile.Apply(wire, receiver, receiverShortcuts, null));
        Assert.NotEqual(language, receiver.UiLanguage);
        Assert.Equal(saved.Id, receiver.Workspace);
        Assert.Equal(custom, Assert.Single(receiver.Workspaces).Name);
        Assert.Equal("Filtros", receiver.Workspaces[0].InspectorTab);
        Assert.Equal(local.HiddenInspectorTabs, receiver.HiddenInspectorTabs);
        Assert.Equal(480, receiver.InspectorWidth);
        Assert.Equal(key, Assert.Single(receiverShortcuts.GetKeys(actionId)));
        Assert.True(WorkspaceProfiles.Remove(receiver, saved.Id));
        Assert.Equal(WorkspaceProfiles.EditingId, receiver.Workspace);
    }
}
