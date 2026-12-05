using System.ComponentModel;
using System.Diagnostics;
using Rodaje.App.Services;
using Rodaje.App.Services.Crashes;
using Rodaje.App.Services.Packages.Download;
using Rodaje.App.Services.Settings;
using Rodaje.App.Services.Shortcuts;
using Rodaje.App.Services.Updates;

namespace Rodaje.App.Shell;

/// <summary>
/// Aviso de versión nueva: al arrancar (como mucho una vez al día) y en Ayuda › Buscar actualizaciones…, con la barra
/// de avisos de la ventana. «Ver novedades» abre la página de la release y «Más tarde» calla esa versión.
/// </summary>
#pragma warning disable CA1001 // Lo descartable se libera en OnClosed (MainWindow.xaml.cs).
internal sealed partial class MainWindow
#pragma warning restore CA1001
{
    private bool _checkingUpdates;

    private void AttachUpdates() =>
        _bindings.Add(_router.Bind(ShellShortcuts.CheckUpdates, () => UiTask.Run(CheckForUpdatesAsync(manual: true))));

    /// <summary>Cuando la ventana ya se ve (no en las mediciones ni en la autoprueba, que no tocan la red).</summary>
    private void StartUpdateCheck()
    {
        if (!_options.IsAutomated)
        {
            UiTask.Run(CheckForUpdatesAsync(manual: false));
        }
    }

    /// <summary>
    /// Consulta fuera del hilo de la interfaz y avisa aquí. Al arrancar, un fallo o una versión descartada no dicen nada;
    /// a mano se responde siempre, también «tienes la última» y «no se pudo comprobar».
    /// </summary>
    private async Task CheckForUpdatesAsync(bool manual)
    {
        if (_checkingUpdates)
        {
            return;
        }

        _checkingUpdates = true;
        try
        {
            AppSettings settings = _settings.Current;
            var checker = new UpdateChecker(new GitHubReleaseSource(CatalogSource.AppVersion), CatalogSource.AppVersion);
            UpdateCheckResult result = await checker.CheckAsync(settings, manual).ConfigureAwait(true);
            if (_closed)
            {
                return;
            }

            UpdateDisplayText text = UpdateDisplayText.Current;
            if (text.Notice(result, checker.Current, manual) is not { } notice)
            {
                return;
            }

            if (notice.Release is { } release)
            {
                Session.Notify(NotificationSeverity.Informational, notice.Title, notice.Detail,
                    new NotificationAction(text.Get("ReleaseNotes"), () => OpenReleasePage(release)),
                    new NotificationAction(text.Get("Later"), () => UpdateChecker.Dismiss(settings, release)));
            }
            else
            {
                NotificationSeverity severity = notice.Status == UpdateCheckStatus.UpToDate
                    ? NotificationSeverity.Success : NotificationSeverity.Warning;
                Session.Notify(severity, notice.Title, notice.Detail);
            }
        }
        finally
        {
            _checkingUpdates = false;
        }
    }

    private void OpenReleasePage(PublishedRelease release)
    {
        try
        {
            using Process? _ = Rodaje.App.Shell.SystemAccess.Start(new ProcessStartInfo(release.Url.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            UpdateDisplayText text = UpdateDisplayText.Current;
            Session.Notify(NotificationSeverity.Warning, text.Get("BrowserFailed"), text.BrowserFailure(release, ex.Message));
        }
    }
}
