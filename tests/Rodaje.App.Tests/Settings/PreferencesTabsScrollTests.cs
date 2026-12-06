using System.Xml.Linq;

namespace Rodaje.App.Tests.Settings;

/// <summary>R5 del repaso del 19-nov: en una ventana de 1440×900, Rendimiento no mostraba el tope de GB ni «Borrar el render en caché».</summary>
public sealed class PreferencesTabsScrollTests
{
    [Fact]
    public void EveryTabWithManyControlsScrolls()
    {
        string path = Path.Combine(RepositoryRoot(), "src", "Rodaje.App", "Views", "Preferences", "PreferencesView.xaml");
        XNamespace ui = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XElement[] tabs = [.. XDocument.Load(path).Descendants(ui + "TabViewItem")];

        Assert.NotEmpty(tabs);
        foreach (XElement tab in tabs)
        {
            string header = (string?)tab.Attribute("Header") ?? "?";
            XElement? content = tab.Elements().FirstOrDefault();
            bool scrolls = content?.Name == ui + "ScrollViewer";
            int controls = tab.Descendants().Count(e => e.Name != ui + "StackPanel" && e.Name != ui + "ScrollViewer");
            Assert.True(scrolls || controls <= 4, $"La pestaña «{header}» tiene {controls} controles y no se desplaza: en una ventana baja quedan fuera de vista.");
        }

        // The labels are localized. Identify the performance tab by the cache controls that must stay in reach.
        XNamespace xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
        XElement performance = Assert.Single(tabs, tab => tab.Descendants(ui + "NumberBox")
            .Any(e => (string?)e.Attribute(xaml + "Name") == "RenderCacheCapBox"));
        XElement scroller = Assert.Single(performance.Elements());
        Assert.Equal(ui + "ScrollViewer", scroller.Name);
        Assert.Single(scroller.Descendants(ui + "NumberBox"), e => (string?)e.Attribute(xaml + "Name") == "RenderCacheCapBox");
        Assert.Single(scroller.Descendants(ui + "Button"), e => (string?)e.Attribute(xaml + "Name") == "RenderCacheClearButton");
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
