using Rodaje.App.Localization;
using Rodaje.App.Services.Operations;
using Rodaje.App.Services.Packages;
using Rodaje.App.Views.Plugins.Logic;
using Rodaje.Packages;

namespace Rodaje.App.Tests.Packages;

public sealed class PluginDownloadLocalizationTests
{
    [Theory]
    [InlineData("en", "42%", "Package · 42%", "Module · 42%", "Installing…", "Model 2 of 3: mô-hình {0} (1.5 GB) · 100%")]
    [InlineData("es", "42 %", "Paquete · 42 %", "Módulo · 42 %", "Instalando…", "Modelo 2 de 3: mô-hình {0} (1,5 GB) · 100 %")]
    public void ProgressDistinguishesArchiveFromIndividualModels(
        string locale, string percent, string package, string module, string installing, string model)
    {
        var ui = new PluginDownloadText(new UiText(locale));
        var content = new InstallProgress(.42, "Paquete") { Kind = InstallProgressKind.Package };
        var moduleArchive = new InstallProgress(.42, "Módulo") { Kind = InstallProgressKind.Module };
        var modelFile = new InstallProgress(1, "Modelo 2 de 3: mô-hình {0} (1,5 GB)")
        {
            Kind = InstallProgressKind.Model, ModelIndex = 2, ModelCount = 3, ModelId = "mô-hình {0}", ModelSize = 3L << 29,
        };
        Assert.Equal(percent, ui.Progress(new InstallProgress(.42, ""), 42));
        Assert.Equal(package, ui.Progress(content, 42));
        Assert.Equal(module, ui.Progress(moduleArchive, 42));
        Assert.Equal(installing, ui.Progress(content with { Fraction = 1 }, 100));
        Assert.Equal(installing, ui.Progress(moduleArchive with { Fraction = 1 }, 100));
        Assert.Equal(model, ui.Progress(modelFile, 100));
        Assert.Equal("remote {0} · " + percent, ui.Progress(new InstallProgress(.42, "remote {0}"), 42));
        Assert.Equal("Modelo 2 de 3: mô-hình {0} (1,5 GB)", modelFile.Stage);
    }

    [Theory]
    [InlineData("en", "about 40 s left", "Still working; last progress 6 s ago", "Update", "Download models", "is installed, but some models are missing")]
    [InlineData("es", "quedan unos 40 s", "Sigue trabajando; último avance hace 6 s", "Actualizar", "Bajar modelos", "quedó instalado, pero faltan modelos")]
    public void TimingAndResumeTextDistinguishPartialInstallAndRetainRawDetails(
        string locale, string remaining, string stalled, string update, string downloadModels, string installed)
    {
        var text = new UiText(locale);
        var ui = new PluginDownloadText(text);
        var catalog = new PluginCatalogText(text);
        var progress = new OperationSnapshot(.4, 0, 0, "", "Paquete", TimeSpan.FromSeconds(4), TimeSpan.Zero,
            TimeSpan.FromSeconds(40), false, true, false, false);
        Assert.Equal(remaining, ui.Detail(progress));
        var noAdvance = progress with { SinceLastAdvance = TimeSpan.FromSeconds(6), Remaining = null, IsStalled = true };
        Assert.Equal(stalled, ui.Detail(noAdvance));
        Assert.Equal("", ui.Detail(noAdvance with { IsCancelling = true }));
        Assert.Contains(update, ui.Resume(catalog.InstallLabel(true, 0)));
        Assert.Contains(downloadModels, ui.Resume(catalog.InstallLabel(false, 1)));

        var manifest = Assert.IsType<PackageManifest>(ManifestReader.Read("""
            { "formatVersion": 1, "id": "modulo-prueba", "version": "1.2.3", "kind": "module",
              "name": "Mô hình {0}", "author": "Autor", "license": "MIT", "apps": ["rodaje"],
              "module": { "entry": "prueba.exe", "protocol": 1, "functions": ["prueba"] } }
            """).Manifest);
        var result = new InstallResult(new InstalledPackage(manifest, "Dự án", PackageOrigin.Installed), InstallOutcome.Installed, null, []);
        const string raw = "Tệp {0}: connection reset";
        var interrupted = new ModelsPendingException(result, new IOException(raw));
        (string title, string detail) = ui.ModelsPending(interrupted);
        Assert.Contains("Mô hình {0}", title);
        Assert.Contains(installed, title);
        Assert.Contains(downloadModels, detail);
        Assert.EndsWith(raw, detail, StringComparison.Ordinal);
        Assert.DoesNotContain(interrupted.Message, detail, StringComparison.Ordinal);
        Assert.Contains("1.2.3", ui.InstalledVersion(result));
    }
}
