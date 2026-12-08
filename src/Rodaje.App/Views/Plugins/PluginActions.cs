using Microsoft.UI.Xaml.Controls;
using Rodaje.App.Services;
using Rodaje.App.Services.LongActions;
using Rodaje.App.Services.Packages;
using Rodaje.App.Shell;
using Rodaje.App.Views.Plugins.Logic;
using Rodaje.Packages;

namespace Rodaje.App.Views.Plugins;

/// <summary>Instalar un <c>.paquete</c> con su aviso, desde la página de complementos o soltándolo en la biblioteca.</summary>
internal static class PluginActions
{
    public static async Task<bool> InstallAsync(EditorServices services, string path)
    {
        ArgumentNullException.ThrowIfNull(services);
        PluginLocalOperationText text = PluginLocalOperationText.Current;
        PluginCatalogText catalog = PluginCatalogText.Current;
        string fileName = Path.GetFileName(path);
        // Comprobar y copiar un paquete grande tarda: la barra de avisos lo dice (no mientras se espera la respuesta del diálogo).
        LongActionScope? scope = Begin();
        LongActionScope? Begin() => services.LongActions.TryBegin(
            "paquete.instalar", text.Get("Installing"), text.Format("CheckingAndCopying", fileName), showAfter: LongActionService.QuickOperationDelay);
        try
        {
            LocalPackageInstall installation = await services.Packages.InstallLocalFileAsync(path, async () =>
            {
                scope?.Dispose();
                scope = null;
                var dialog = new ContentDialog
                {
                    XamlRoot = services.Shell.XamlRoot,
                    Title = text.Get("TrustTitle"),
                    Content = text.Get("TrustWarning"),
                    PrimaryButtonText = catalog.Get("Install"),
                    SecondaryButtonText = catalog.Get("Cancel"),
                    DefaultButton = ContentDialogButton.Secondary,
                };
                bool approved = await DialogGate.ShowAsync(dialog) == ContentDialogResult.Primary;
                scope = approved ? Begin() : null;
                return approved;
            });
            if (installation.Outcome != LocalInstallOutcome.Installed) return false;
            InstallResult result = installation.Result!;
            services.Session.Notify(NotificationSeverity.Success, text.Format("Installed", catalog.InstalledName(result.Package.Manifest, services.Packages.Catalog)),
                text.InstallDetails(result));
            return true;
        }
        catch (Exception ex)
        {
            services.Session.Notify(NotificationSeverity.Error, text.Format("FileInstallFailed", fileName), text.FailureDetails(ex));
            return false;
        }
        finally
        {
            scope?.Dispose();
        }
    }
}
