using Rodaje.App.Localization;
using Rodaje.App.Services.Packages;
using Rodaje.App.Views.Plugins.Logic;
using Rodaje.Packages;

namespace Rodaje.App.Tests.Packages;

public sealed class PluginCatalogLocalizationTests
{
    [Theory]
    [InlineData("en", "Not installed", "Works in:", "Installed", "Included", "AI module", "1.5 GB")]
    [InlineData("es", "No instalado", "Funciona en:", "Instalado", "Incluido", "módulo de IA", "1,5 GB")]
    public void RowsLocalizeStatusButPreserveAuthoredMetadataAndIdentifiers(
        string locale, string absent, string worksIn, string installed, string bundled, string moduleLabel, string size)
    {
        var ui = new PluginCatalogText(new UiText(locale));
        PackageCatalog catalog = PackageService.LoadBundledCatalog();
        var item = Assert.IsType<CatalogEntry>(catalog.Find("modulo-vision"));
        string[] apps = [.. item.Apps.Select(catalog.AppName)];
        var entry = new PluginEntry(item.Id, item.Kind, item.Name, item.Description, item.Repository, apps, null, item);
        Assert.Equal(absent, ui.State(entry, 0));
        Assert.Equal(worksIn + (locale == "es" ? " Rodaje, Editor de fotos (en planes)" : " Rodaje, Photo Editor (planned)"), ui.WorksIn(entry));
        Assert.Equal("modulo-vision", entry.Id);
        Assert.Equal("https://github.com/Dathinel/modulo-vision", entry.Repository!.AbsoluteUri);
        Assert.Equal(item.Name, entry.Name);
        Assert.Equal(item.Description, entry.Description);

        const string metadata = """
            {
              "formatVersion": 1, "id": "modulo-vision", "version": "2.3.4", "kind": "module",
              "name": "Hình ảnh {0}", "author": "Autor", "license": "MIT", "apps": ["rodaje"],
              "module": { "entry": "vision.exe", "protocol": 1, "functions": ["matte"] }
            }
            """;
        ManifestResult read = ManifestReader.Read(metadata);
        var manifest = Assert.IsType<PackageManifest>(read.Manifest);
        var local = new InstalledPackage(manifest, "Dự án {1}", PackageOrigin.Installed);
        entry = entry with { Installed = local, Name = manifest.Name };
        Assert.Equal(installed + " · 2.3.4", ui.State(entry, 0));
        Assert.Contains(size, ui.State(entry, 3L << 29));
        Assert.Equal(moduleLabel, ui.Contents(manifest));
        var effect = new PackageItem("golpe", ItemKind.Sound, "Tiếng {0}", "golpe.wav");
        var content = manifest with { Kind = PackageKind.Content, Module = null, Items = [effect] };
        Assert.Equal(locale == "es" ? "1 elemento" : "1 item", ui.Contents(content));
        Assert.Equal(locale == "es" ? "2 elementos" : "2 items", ui.Contents(content with { Items = [effect, effect with { Id = "otro" }] }));
        Assert.Equal("Hình ảnh {0}", entry.Name);
        Assert.Equal("Dự án {1}", entry.Installed!.Directory);
        Assert.Equal(bundled + " · 2.3.4", ui.State(entry with { Installed = local with { Origin = PackageOrigin.Bundled } }, 3L << 29));
    }

    [Fact]
    public void EveryBundledModuleCardHasEnglishTextAndKeepsTheSpanishOriginal()
    {
        var english = new PluginCatalogText(new UiText("en"));
        var spanish = new PluginCatalogText(new UiText("es"));
        PackageCatalog catalog = PackageService.LoadBundledCatalog();
        CatalogEntry[] modules = [.. catalog.Entries.Where(e => e.Kind == PackageKind.Module)];
        Assert.NotEmpty(modules);
        foreach (CatalogEntry module in modules)
        {
            var entry = new PluginEntry(module.Id, module.Kind, module.Name, module.Description, module.Repository, [], null, module);

            Assert.NotEqual(entry.Name, english.DisplayName(entry));
            Assert.NotEqual(entry.Description, english.DisplayDescription(entry));
            Assert.Equal(entry.Name, spanish.DisplayName(entry));
            Assert.Equal(entry.Description, spanish.DisplayDescription(entry));
            Assert.Equal("Not installed", english.LibraryState(entry));
            Assert.Equal("No instalado", spanish.LibraryState(entry));

            // Unknown/locally installed modules and non-official catalog sources retain both authored fields.
            Assert.Equal(entry.Name, english.DisplayName(entry with { Catalog = null }));
            Assert.Equal(entry.Description, english.DisplayDescription(entry with { Catalog = null }));
            var otherSource = entry with { Catalog = module with { Repository = new Uri("https://github.com/example/custom") } };
            Assert.Equal(entry.Name, english.DisplayName(otherSource));
            Assert.Equal(entry.Description, english.DisplayDescription(otherSource));
        }
    }

    [Theory]
    [InlineData("en", "AI Vision", "Installed · 2.3.4")]
    [InlineData("es", "Visión con IA", "Instalado · 2.3.4")]
    public void InstalledModuleCardLocalizesStatusButRetainsAnAuthoredCustomName(string locale, string name, string status)
    {
        var ui = new PluginCatalogText(new UiText(locale));
        CatalogEntry module = Assert.IsType<CatalogEntry>(PackageService.LoadBundledCatalog().Find("modulo-vision"));
        var entry = new PluginEntry(module.Id, module.Kind, module.Name, module.Description, module.Repository, [], null, module);
        Assert.Equal(name, ui.DisplayName(entry));
        const string metadata = """
            {
              "formatVersion": 1, "id": "modulo-vision", "version": "2.3.4", "kind": "module",
              "name": "Hình ảnh {0}", "author": "Autor", "license": "MIT", "apps": ["rodaje"],
              "module": { "entry": "vision.exe", "protocol": 1, "functions": ["matte"] }
            }
            """;
        var manifest = Assert.IsType<PackageManifest>(ManifestReader.Read(metadata).Manifest);
        var installed = new InstalledPackage(manifest, "Dự án", PackageOrigin.Installed);
        var custom = entry with { Installed = installed, Name = manifest.Name };
        Assert.Equal("Hình ảnh {0}", ui.DisplayName(custom));
        Assert.Equal(status, ui.LibraryState(custom));
        Assert.Equal("modulo-vision", custom.Id);
    }

    [Fact]
    public void AllBundledPacksHaveEnglishCardCopyWithoutRenamingAuthoredMetadata()
    {
        var en = new PluginCatalogText(new UiText("en"));
        var es = new PluginCatalogText(new UiText("es"));
        PackageCatalog catalog = PackageService.LoadBundledCatalog();
        CatalogEntry[] packs = [.. catalog.Entries.Where(e => e.Kind == PackageKind.Content)];
        Assert.NotEmpty(packs);
        foreach (CatalogEntry pack in packs)
        {
            var entry = new PluginEntry(pack.Id, pack.Kind, pack.Name, pack.Description, pack.Repository, [], null, pack);
            Assert.NotEqual(entry.Description, en.DisplayDescription(entry));
            Assert.Equal(entry.Name, es.DisplayName(entry));
            Assert.Equal(entry.Description, es.DisplayDescription(entry));
            Assert.Equal(entry.Name, en.DisplayName(entry with { Catalog = null }));
            Assert.Equal(entry.Description, en.DisplayDescription(entry with { Catalog = null }));
            Assert.Equal("Tên gói {0}", en.DisplayName(entry with { Name = "Tên gói {0}" }));
        }

        CatalogEntry camera = Assert.IsType<CatalogEntry>(catalog.Find("rodaje-camaras"));
        const string text = """
            {
              "formatVersion": 1, "id": "rodaje-camaras", "version": "1.0.0", "kind": "content",
              "name": "Cámaras", "author": "Dathinel", "license": "MIT", "apps": ["rodaje"],
              "items": [{ "id": "prueba", "kind": "text-style", "name": "Prueba" }]
            }
            """;
        var manifest = Assert.IsType<PackageManifest>(ManifestReader.Read(text).Manifest);
        Assert.Equal("Camera Looks", en.InstalledName(manifest, catalog));
        Assert.Equal("Cámaras", es.InstalledName(manifest, catalog));
        var row = new PluginEntry(camera.Id, camera.Kind, manifest.Name, camera.Description, camera.Repository, [],
            new InstalledPackage(manifest, "Cameras", PackageOrigin.Installed), camera);
        Assert.Equal("Camera Looks", en.DisplayName(row));
        Assert.Equal("Cámaras", row.Installed!.Manifest.Name);
    }

    [Theory]
    [InlineData("en", "Download models", "Update", "Install", "Technical details:")]
    [InlineData("es", "Bajar modelos", "Actualizar", "Instalar", "Detalles técnicos:")]
    public void DownloadLabelsKeepVerificationAndRawDiagnosticsSeparate(
        string locale, string models, string update, string install, string details)
    {
        var ui = new PluginCatalogText(new UiText(locale));
        const string remoteText = "Dự án {0}: σ";
        Assert.Equal(models, ui.InstallLabel(hasUpdate: false, missingModelBytes: 1));
        Assert.Equal(update, ui.InstallLabel(hasUpdate: true, missingModelBytes: 1));
        Assert.Equal(install, ui.InstallLabel(hasUpdate: false, missingModelBytes: 0));
        Assert.Contains("SHA-256", ui.DownloadNotice(downloadsAvailable: true, diagnostic: null));
        Assert.Contains(details + " " + remoteText, ui.DownloadNotice(downloadsAvailable: true, diagnostic: remoteText));
        Assert.Contains(details + " " + remoteText, ui.InstallTooltip(false, 0, false, remoteText));
        Assert.Contains(".paquete", ui.DownloadNotice(downloadsAvailable: false, diagnostic: null));
        Assert.Contains("GitHub", ui.InstallTooltip(true, 0, true, null));
        Assert.Contains("Hugging Face", ui.InstallTooltip(false, 1, false, remoteText));
    }
}
