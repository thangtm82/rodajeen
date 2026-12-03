using System.Xml.Linq;
using Rodaje.App.Localization;
using Rodaje.App.Views.Inspector;

namespace Rodaje.App.Tests.Inspector;

public sealed class InspectorTransitionTabContractTests
{
    private readonly UiText _english = new("en");
    private readonly UiText _spanish = new("es");
    private readonly UiText _pseudo = new("qps-ploc");
    [Fact]
    public void TransitionHasAContextualInspectorTab()
    {
        string root = RepositoryRoot();
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        XNamespace p = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XElement inspector = XDocument.Load(Path.Combine(root, "src", "Rodaje.App", "Views", "Inspector", "InspectorView.xaml")).Root!;

        XElement tab = Assert.Single(inspector.Descendants(p + "RadioButton"),
            element => (string?)element.Attribute(x + "Name") == "TransitionTab");
        Assert.Equal("Transition", (string?)tab.Attribute("Tag"));
        Assert.Equal("Transición", InspectorTabText.Display(_spanish, "Transition"));
        Assert.Equal("Transition", InspectorTabText.Display(_english, "Transition"));
        Assert.Equal("Collapsed", (string?)tab.Attribute("Visibility"));
        Assert.Contains(inspector.Descendants(), element => (string?)element.Attribute(x + "Name") == "TransitionPanel");
        string code = File.ReadAllText(Path.Combine(root, "src", "Rodaje.App", "Views", "Inspector", "InspectorView.xaml.cs"));
        Assert.Contains("Show(Tab.Transition)", code, StringComparison.Ordinal);
        Assert.Contains("Show(Tab.Properties)", code, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Properties", "Properties", "Propiedades")]
    [InlineData("Text", "Text", "Texto")]
    [InlineData("Speed", "Speed", "Velocidad")]
    [InlineData("Filters", "Filters", "Filtros")]
    [InlineData("Masks", "Masks", "Máscaras")]
    [InlineData("Graph", "Graph", "Gráfica")]
    [InlineData("Tracking", "Tracking", "Seguimiento")]
    [InlineData("Dynamics", "Dynamics", "Dinámica")]
    [InlineData("Transition", "Transition", "Transición")]
    public void TabsShareMenuTextWithoutChangingWorkspaceNames(string id, string english, string legacy)
    {
        string root = RepositoryRoot();
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        XNamespace p = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XElement inspector = XDocument.Load(Path.Combine(root, "src", "Rodaje.App", "Views", "Inspector", "InspectorView.xaml")).Root!;
        XElement tab = Assert.Single(inspector.Descendants(p + "RadioButton"),
            element => (string?)element.Attribute(x + "Name") == id + "Tab");
        Assert.Equal(id, (string?)tab.Attribute("Tag"));
        Assert.Contains(tab.Descendants(p + "TextBlock"), element => (string?)element.Attribute(x + "Name") == id + "Label");

        XElement menu = XDocument.Load(Path.Combine(root, "src", "Rodaje.App", "Shell", "TitleBar.xaml")).Root!;
        Assert.Single(menu.Descendants(p + "MenuFlyoutItem"),
            element => (string?)element.Attribute("Tag") == "inspector:" + id);

        Assert.Equal(english, InspectorTabText.Display(_english, id));
        Assert.Equal(legacy, InspectorTabText.Display(_spanish, id));
        Assert.NotEqual(english, InspectorTabText.Display(_pseudo, id));
        Assert.Equal(legacy, InspectorTabText.WorkspaceName(id));
    }

    [Theory]
    [InlineData("en", "Jobs", "Jobs (3)")]
    [InlineData("es", "Trabajos", "Trabajos (3)")]
    public void JobsShowsTheActiveCountWithoutRenamingTheMenu(string language, string title, string counted)
    {
        UiText text = language == "en" ? _english : _spanish;
        Assert.Equal(title, InspectorTabText.Display(text, "Jobs"));
        Assert.Equal(title, InspectorTabText.Jobs(text, 0));
        Assert.Equal(counted, InspectorTabText.Jobs(text, 3));
    }

    private static string RepositoryRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Rodaje.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("No encuentro Rodaje.slnx subiendo desde las pruebas.");
    }
}
