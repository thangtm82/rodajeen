using Rodaje.App.Localization;
using Rodaje.App.Services.Shortcuts;
using Rodaje.App.Services.Updates;

namespace Rodaje.App.Tests.Updates;

[Collection("StillImageDefaults")]
public sealed class UpdateDisplayLocalizationTests
{
    [Theory]
    [InlineData("en", "App updates", "App updates…", "This build does not check for app updates.")]
    [InlineData("es", "Actualizaciones de la aplicación", "Actualizaciones de la aplicación…", "Esta compilación no comprueba si hay actualizaciones.")]
    public void HelpAndPreferencesExplainTheOfflinePolicy(string language, string title, string menu, string help)
    {
        var ui = new UiText(language);
        var text = new UpdateDisplayText(ui);

        Assert.Equal(title, text.Title);
        Assert.StartsWith(help, text.Help, StringComparison.Ordinal);
        Assert.Contains("RodajeEN", text.Help, StringComparison.Ordinal);
        Assert.DoesNotContain("https://", text.Help, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("help.checkUpdates", ShellShortcuts.CheckUpdates);
        var action = Assert.Single(ShellShortcuts.Catalog, a => a.Id == ShellShortcuts.CheckUpdates);
        Assert.Equal(menu, ui.Get("Shell.Menu.Action." + action.Id));
        var shortcut = ShortcutDisplay.Describe(action, ui);
        Assert.Equal(menu, shortcut.Label);
        Assert.Contains(language == "en" ? "without going online" : "sin consultar Internet", shortcut.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void SharedShellDoesNotStartAnUpdateCheckOrAttachAReleaseAction()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Rodaje.slnx")))
            root = root.Parent;
        Assert.NotNull(root);

        string app = Path.Combine(root.FullName, "src", "Rodaje.App");
        string StartupFile(string file) => File.ReadAllText(Path.Combine(app, "Shell", file));
        Assert.DoesNotContain("StartUpdateCheck", StartupFile("MainWindow.xaml.cs"), StringComparison.Ordinal);
        Assert.Contains("AttachUpdates();", StartupFile("MainWindow.Workflow.cs"), StringComparison.Ordinal);
        string manual = StartupFile("MainWindow.Updates.cs");
        Assert.Contains("_router.Bind(ShellShortcuts.CheckUpdates", manual, StringComparison.Ordinal);
        Assert.Contains("Session.Notify(NotificationSeverity.Informational, text.Title, text.Help);", manual, StringComparison.Ordinal);
        foreach (string forbidden in new[] { "UpdateChecker", "ProcessStartInfo", "SystemAccess.Start", "NotificationAction", "https://" })
            Assert.DoesNotContain(forbidden, manual, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(app, "Services", "Updates", "GitHubReleaseSource.cs")));
        Assert.DoesNotContain("CheckUpdatesBox", File.ReadAllText(Path.Combine(app, "Views", "Preferences", "PreferencesView.xaml")), StringComparison.Ordinal);
    }
}
