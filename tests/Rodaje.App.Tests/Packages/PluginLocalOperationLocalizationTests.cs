using Rodaje.App.Localization;
using Rodaje.App.Views.Plugins.Logic;
using Rodaje.Packages;
using Rodaje.Packages.Download;

namespace Rodaje.App.Tests.Packages;

public sealed class PluginLocalOperationLocalizationTests
{
    [Theory]
    [InlineData("en", "Checking and copying “Gói {0}.paquete”", "Installed “Hình {1}”", "Uninstall “Hình {1}”?",
        "Version 1.2.3, 1 item.", "Updated from 1.0.0 to 1.2.3.", "Reinstalled version 1.2.3.", "Reverted to version 1.2.3.")]
    [InlineData("es", "Comprobando y copiando «Gói {0}.paquete»", "«Hình {1}» instalado", "¿Desinstalar «Hình {1}»?",
        "Versión 1.2.3, 1 elemento.", "Se actualizó de la 1.0.0 a la 1.2.3.", "Se reinstaló la 1.2.3.", "Se volvió a la 1.2.3.")]
    public void InstallAndUninstallCaptionsPreserveNamesVersionsAndWarnings(
        string locale, string copying, string installedTitle, string uninstallTitle,
        string added, string updated, string reinstalled, string downgraded)
    {
        var text = new PluginLocalOperationText(new UiText(locale));
        var manifest = Assert.IsType<PackageManifest>(ManifestReader.Read("""
            { "formatVersion": 1, "id": "paquete-prueba", "version": "1.2.3", "kind": "content",
              "name": "Hình {1}", "author": "Autor", "license": "MIT", "apps": ["rodaje"],
              "items": [{ "id": "prueba", "kind": "text-style", "name": "Prueba" }] }
            """).Manifest);
        var package = new InstalledPackage(manifest, "Dự án {2}", PackageOrigin.Installed);
        const string rawWarning = "Tệp {0} · raw";
        var result = new InstallResult(package, InstallOutcome.Installed, null, []);
        Assert.Equal(copying, text.Format("CheckingAndCopying", "Gói {0}.paquete"));
        Assert.Equal(installedTitle, text.Format("Installed", manifest.Name));
        Assert.Equal(uninstallTitle, text.Format("UninstallTitle", manifest.Name));
        Assert.Equal(added, text.InstallDetails(result));
        string expectedWarnings = locale == "es" ? "El complemento se instaló con advertencias. Detalles técnicos: " : "The add-on was installed with warnings. Technical details: ";
        Assert.Equal(updated + "\n" + expectedWarnings + rawWarning, text.InstallDetails(result with
        {
            Outcome = InstallOutcome.Updated, PreviousVersion = PackageVersion.Parse("1.0.0"), Warnings = [rawWarning],
        }));
        Assert.Equal(reinstalled, text.InstallDetails(result with { Outcome = InstallOutcome.Reinstalled }));
        Assert.Equal(downgraded, text.InstallDetails(result with { Outcome = InstallOutcome.Downgraded }));
        Assert.Equal("paquete-prueba", package.Manifest.Id);
        Assert.Equal("Dự án {2}", package.Directory);
    }

    [Theory]
    [InlineData("en", "The downloaded file or catalog could not be verified.", "Close other Rodaje windows", "Technical details: ")]
    [InlineData("es", "No se pudo verificar el archivo descargado o el catálogo.", "Cierra las otras ventanas de Rodaje", "Detalles técnicos: ")]
    public void TypedFailuresHaveLocalizedActionsAndKeepDiagnosticsAsData(
        string locale, string verification, string closeWindows, string details)
    {
        var text = new PluginLocalOperationText(new UiText(locale));
        const string raw = "Thông tin {0} · SHA-256";
        string signature = text.FailureDetails(new DownloadVerificationException(raw));
        Assert.StartsWith(verification, signature, StringComparison.Ordinal);
        Assert.EndsWith(details + raw, signature, StringComparison.Ordinal);
        string replace = text.FailureDetails(new PackageInstallException(raw, new PackageReplaceBlockedException()));
        Assert.StartsWith(closeWindows, replace, StringComparison.Ordinal);
        Assert.EndsWith(details + raw, replace, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("en", "Rodaje add-ons", "Install this program?", "signed catalog", "trust its source", "will still open", "until you reinstall")]
    [InlineData("es", "Complementos de Rodaje", "¿Instalar este programa?", "catálogo firmado", "confías en el origen", "siguen abriendo", "hasta que lo vuelvas a instalar")]
    public void LocalPickerAndConfirmationRetainScopeAndExplainConsequences(
        string locale, string filter, string trustTitle, string signedCatalog, string trustSource, string projectOpens, string reinstall)
    {
        var text = new PluginLocalOperationText(new UiText(locale));
        Assert.Equal((filter, "*.paquete"), text.PackageFilter);
        Assert.Equal(trustTitle, text.Get("TrustTitle"));
        Assert.Contains(signedCatalog, text.Get("TrustWarning"));
        Assert.Contains(trustSource, text.Get("TrustWarning"));
        Assert.Contains(projectOpens, text.Get("UninstallWarning"));
        Assert.Contains(reinstall, text.Get("UninstallWarning"));
    }
}
