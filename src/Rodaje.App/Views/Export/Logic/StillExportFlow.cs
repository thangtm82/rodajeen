using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Crashes;
using Rodaje.App.Services.Format;
using Rodaje.Export.Still;
using Rodaje.Media.Export;

namespace Rodaje.App.Views.Export;

/// <summary>
/// La lógica de «Exportar fotograma» sin WinUI: una exportación a la vez, el aviso «Exportando fotograma» con su botón
/// «Cancelar», el reintento «Exportar sin él» y la cancelación al cerrar la ventana. El diálogo de guardar y la
/// exportación de verdad llegan como funciones, para probarla con un exportador falso.
/// </summary>
/// <remarks>
/// Se usa desde un solo hilo (el de la interfaz en la app): no tiene cerrojos. <see cref="StartAsync"/> nunca lanza;
/// todo error termina en un aviso.
/// </remarks>
internal sealed partial class StillExportFlow : IDisposable
{
    private readonly Func<StillRequest?> _ask;
    private readonly Func<StillRequest, CancellationToken, Task<StillResult>> _export;
    private readonly Action<EditorNotification> _notify;
    private readonly UiText? _text;
    /// <summary>La exportación en marcha (o el diálogo de guardar abierto); <c>null</c> si no hay ninguna.</summary>
    private CancellationTokenSource? _running;
    private bool _disposed;

    /// <param name="ask">Abre el diálogo de guardar; <c>null</c> si se cancela.</param>
    /// <param name="export">Exporta el fotograma; la cancelación llega como <see cref="OperationCanceledException"/> o
    /// <see cref="ExportException"/> con <see cref="ExportErrorCode.Canceled"/>.</param>
    /// <param name="notify">Muestra un aviso en la barra de mensajes.</param>
    public StillExportFlow(
        Func<StillRequest?> ask,
        Func<StillRequest, CancellationToken, Task<StillResult>> export,
        Action<EditorNotification> notify, UiText? text = null)
    {
        ArgumentNullException.ThrowIfNull(ask);
        ArgumentNullException.ThrowIfNull(export);
        ArgumentNullException.ThrowIfNull(notify);
        _ask = ask;
        _export = export;
        _notify = notify;
        _text = text;
    }

    /// <summary>Si hay una exportación en marcha (o el diálogo de guardar abierto).</summary>
    public bool IsRunning => _running is not null;

    /// <summary>Cancela la exportación que haya, sin avisar de la cancelación (la ventana se cierra).</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _running?.Cancel();
    }

    /// <summary>Lanza una exportación (con <paramref name="request"/>, el reintento «exportar sin él») si no hay otra.</summary>
    /// <returns>Una tarea que termina con la exportación; no lanza.</returns>
    public async Task StartAsync(StillRequest? request)
    {
        if (_disposed)
        {
            return;
        }

        if (_running is { } current)
        {
            // Ctrl+Mayús+E repetido: no se lanza otra; se recuerda la que va y cómo pararla. Si ya se canceló y aún no
            // termina, se avisa de que hay que esperar: sin aviso, el atajo o «Exportar sin él» parecerían no hacer nada.
            if (current.IsCancellationRequested)
            {
                NotifyCanceling();
            }
            else
            {
                NotifyExporting(current);
            }

            return;
        }

        using var cancel = new CancellationTokenSource();
        _running = cancel;
        try
        {
            request ??= _ask();
            if (request is not null)
            {
                await ExportAsync(request, cancel);
            }
        }
#pragma warning disable CA1031 // Un fotograma que falla no debe cerrar la app: se avisa.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            _notify(new EditorNotification(NotificationSeverity.Error, T("ExportFailed", "No se pudo exportar el fotograma"), ex.Message));
        }
        finally
        {
            _running = null;
        }
    }

    /// <summary>Lanza una captura rápida directa (sin diálogo de guardar) y notifica al terminar.</summary>
    public async Task CaptureAsync(StillRequest request, Action<StillResult> onCompleted)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(onCompleted);
        if (_disposed)
        {
            return;
        }

        if (_running is { } current)
        {
            if (current.IsCancellationRequested)
            {
                NotifyCanceling();
            }
            else
            {
                NotifyExporting(current);
            }

            return;
        }

        using var cancel = new CancellationTokenSource();
        _running = cancel;
        try
        {
            NotifyExporting(cancel);
            StillResult result = await _export(request, cancel.Token);
            onCompleted(result);
        }
        catch (Exception error) when (cancel.IsCancellationRequested
            && error is OperationCanceledException or ExportException { Code: ExportErrorCode.Canceled })
        {
            if (!_disposed)
            {
                NotifyCanceled();
            }
        }
        catch (ExportException error)
        {
            ExportErrorView view = StillExportText.Error(_text, error);
            NotificationAction? action = view.Action == ExportErrorAction.ContinueWithout && !request.ContinueWithoutMissing
                ? new NotificationAction(view.ActionText ?? T("ContinueWithout", "Exportar sin él"), () => UiTask.Run(CaptureAsync(request with { ContinueWithoutMissing = true }, onCompleted)))
                : null;
            _notify(new EditorNotification(NotificationSeverity.Error, view.Title, view.Message, action));
        }
#pragma warning disable CA1031
        catch (Exception ex)
#pragma warning restore CA1031
        {
            _notify(new EditorNotification(NotificationSeverity.Error, T("CaptureFailed", "No se pudo capturar el fotograma"), ex.Message));
        }
        finally
        {
            _running = null;
        }
    }

    private async Task ExportAsync(StillRequest request, CancellationTokenSource cancel)
    {
        NotifyExporting(cancel);
        try
        {
            StillResult result = await _export(request, cancel.Token);
            _notify(new EditorNotification(NotificationSeverity.Success, T("Exported", "Fotograma exportado"),
                _text is { } text ? StillExportText.Format(text, "SavedFile", result.Frame, result.OutputPath, result.Width, result.Height)
                    : string.Create(SpanishNumbers.Format, $"Fotograma {result.Frame} guardado en «{result.OutputPath}» ({result.Width}×{result.Height}).")));
        }
        // Solo la cancelación de verdad: un disco lleno justo al pulsar «Cancelar» se avisa como lo que es.
        catch (Exception error) when (cancel.IsCancellationRequested
            && error is OperationCanceledException or ExportException { Code: ExportErrorCode.Canceled })
        {
            if (!_disposed)
            {
                NotifyCanceled();
            }
        }
        catch (ExportException error)
        {
            ExportErrorView view = StillExportText.Error(_text, error);
            NotificationAction? action = view.Action == ExportErrorAction.ContinueWithout && !request.ContinueWithoutMissing
                ? new NotificationAction(view.ActionText ?? T("ContinueWithout", "Exportar sin él"), () => UiTask.Run(StartAsync(request with { ContinueWithoutMissing = true })))
                : null;
            _notify(new EditorNotification(NotificationSeverity.Error, view.Title, view.Message, action));
        }
    }

    private string T(string key, string fallback) => _text is { } text ? StillExportText.Format(text, key) : fallback;

    private void NotifyCanceling() =>
        _notify(new EditorNotification(NotificationSeverity.Informational, T("Canceling", "Cancelando el fotograma…"),
            T("WaitForCancel", "La exportación anterior aún se está deteniendo; vuelve a intentarlo cuando termine.")));

    private void NotifyCanceled() =>
        _notify(new EditorNotification(NotificationSeverity.Informational, T("Canceled", "Fotograma cancelado"),
            T("NothingSaved", "No se guardó ningún archivo.")));

    /// <summary>El indicador de «exportando»: un aviso con el botón para cancelar.</summary>
    private void NotifyExporting(CancellationTokenSource cancel) =>
        _notify(new EditorNotification(NotificationSeverity.Informational, T("Exporting", "Exportando fotograma…"),
            T("ExportingHint", "Se guarda el fotograma del cursor; el atajo no lanza otro hasta que termine."),
            new NotificationAction(T("Cancel", "Cancelar"), () =>
            {
                if (ReferenceEquals(_running, cancel))
                {
                    cancel.Cancel();
                }
            })));
}
