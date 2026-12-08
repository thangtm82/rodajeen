using Rodaje.App.Localization;
using Rodaje.App.Services.Operations;
using Rodaje.App.Services.Packages;
using Rodaje.Packages;

namespace Rodaje.App.Views.Plugins.Logic;

internal sealed class PluginDownloadText(UiText text)
{
    internal static PluginDownloadText Current => new(UiText.Current);

    internal string Get(string key) => text.Get("Plugins.Download." + key);

    internal string Format(string key, params object[] args) => text.Format("Plugins.Download." + key, args);

    internal string Progress(InstallProgress progress, double percent)
    {
        if (progress.Fraction >= 1 && progress.Kind != InstallProgressKind.Model
            && (progress.Kind != InstallProgressKind.Unspecified || progress.Stage is "" or "Paquete" or "Módulo"))
        {
            return Get("Installing");
        }

        string stage = progress.Kind switch
        {
            InstallProgressKind.Package => Get("Package"),
            InstallProgressKind.Module => Get("Module"),
            InstallProgressKind.Model => Format("ModelOf", progress.ModelIndex, progress.ModelCount,
                progress.ModelId!, new PluginCatalogText(text).Size(progress.ModelSize)),
            _ => progress.Stage,
        };
        string value = text.Format("Operation.Percent", percent);
        return string.IsNullOrEmpty(stage) ? value : stage + " · " + value;
    }

    internal string Detail(OperationSnapshot snapshot)
    {
        OperationDisplayText display = OperationDisplayText.For(text, snapshot, includeMessage: false);
        return string.Join(" · ", new[] { display.Main, display.Stalled }.Where(part => part.Length > 0));
    }

    internal string InstalledVersion(InstallResult result) => result.Outcome == InstallOutcome.Updated
        ? new PluginLocalOperationText(text).Format("Updated", result.PreviousVersion!, result.Package.Manifest.Version)
        : Format("Version", result.Package.Manifest.Version);

    internal string Resume(string action) => Format("Resume", action);

    internal (string Title, string Detail) ModelsPending(ModelsPendingException pending, string? displayName = null)
    {
        string module = displayName ?? pending.Result.Package.Manifest.Name;
        string detail = Format("PendingHelp", new PluginCatalogText(text).Get("DownloadModels"));
        string diagnostic = pending.InnerException?.Message ?? pending.Message;
        return (Format("PendingTitle", module),
            new PluginCatalogText(text).Format("WithDetails", detail, diagnostic));
    }
}
