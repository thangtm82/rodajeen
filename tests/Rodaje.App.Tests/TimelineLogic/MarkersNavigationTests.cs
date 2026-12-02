using System.Xml.Linq;
using Rodaje.App.Localization;

namespace Rodaje.App.Tests.TimelineLogic;

public sealed class MarkersNavigationTests
{
    [Fact]
    public void MarkersAreOutsideLibraryRailAndAvailableFromSequenceMenu()
    {
        string root = RepositoryRoot();
        XElement library = XDocument.Load(Path.Combine(root, "src", "Rodaje.App", "Views", "Library", "LibraryView.xaml")).Root!;
        Assert.DoesNotContain(library.Descendants(), e => (string?)e.Attribute("Tag") == "Markers");
        XElement title = XDocument.Load(Path.Combine(root, "src", "Rodaje.App", "Shell", "TitleBar.xaml")).Root!;
        XNamespace xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
        XElement panel = Assert.Single(title.Descendants(), e => (string?)e.Attribute(xaml + "Name") == "ShellMenuMarkersPanel");
        Assert.Equal("OnMarkersClick", (string?)panel.Attribute("Click"));
        Assert.Equal("ShellMenuMarkers", (string?)panel.Parent?.Attribute(xaml + "Name"));
        Assert.Equal("SequenceMenuRoot", (string?)panel.Parent?.Parent?.Attribute(xaml + "Name"));

        string input = File.ReadAllText(Path.Combine(root, "src", "Rodaje.App", "Views", "Timeline", "TimelineView.Input.cs"));
        Assert.Contains("Text = UiText.Current.Get(\"Markers.EditMenu\")", input, StringComparison.Ordinal);
        Assert.Contains("Text = UiText.Current.Get(\"Markers.Remove\")", input, StringComparison.Ordinal);
        Assert.Contains("MarkerContextRequested?.Invoke(this, marker.Id)", input, StringComparison.Ordinal);
        Assert.Contains("Edits.RemoveMarker(Session.SequenceId, marker.Id)", input, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("en", "Markers panel", "Edit…", "Remove")]
    [InlineData("es", "Panel de marcadores", "Editar…", "Quitar")]
    public void MarkerNavigationCaptionsUseTheUiLanguage(string locale, string panel, string edit, string remove)
    {
        var text = new UiText(locale);
        Assert.Equal(panel, text.Raw("Shell.Menu.Node.ShellMenuMarkersPanel"));
        Assert.Equal(edit, text.Raw("Markers.EditMenu"));
        Assert.Equal(remove, text.Raw("Markers.Remove"));
    }

    [Fact]
    public void BothAddMarkerEntryPointsKeepTheProgramEditPosition()
    {
        string app = Path.Combine(RepositoryRoot(), "src", "Rodaje.App", "Views");
        string timeline = File.ReadAllText(Path.Combine(app, "Timeline", "TimelineView.xaml.cs"));
        string panel = File.ReadAllText(Path.Combine(app, "Markers", "MarkersPanel.xaml.cs"));
        Assert.Contains("Edits.AddMarker(session.SequenceId, session.EditPosition, name)", timeline, StringComparison.Ordinal);
        Assert.Contains("Edits.AddMarker(_session.SequenceId, _session.EditPosition, name)", panel, StringComparison.Ordinal);
    }

    private static string RepositoryRoot()
    {
        for (DirectoryInfo? d = new(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "Rodaje.slnx"))) return d.FullName;
        throw new InvalidOperationException("No encuentro Rodaje.slnx.");
    }
}