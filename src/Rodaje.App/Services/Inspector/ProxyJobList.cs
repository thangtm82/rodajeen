using Rodaje.App.Localization;
using Rodaje.App.Services.Operations;
using Rodaje.Media.Proxies;

namespace Rodaje.App.Services.Inspector;

/// <summary>Una fila de la pestaña Trabajos.</summary>
/// <param name="SourcePath">Original del proxy; identifica la fila.</param>
/// <param name="Title">Nombre del archivo.</param>
/// <param name="Status">Estado en palabras («En cola», «Generando · 42 % · 3,1x», «Listo»…).</param>
/// <param name="Progress">Avance de 0 a 1.</param>
/// <param name="IsActive">En cola o generándose: se puede cancelar.</param>
/// <param name="IsError">Terminó con un error.</param>
/// <param name="Operation">El avance de una fila activa (porcentaje, tiempo restante, último avance) para la vista común.</param>
public sealed record JobRow(string SourcePath, string Title, string Status, double Progress, bool IsActive, bool IsError, OperationProgress? Operation = null);

/// <summary>
/// Los trabajos de proxies a partir de los estados que publica <see cref="MediaSourceResolver"/>: aparece una fila
/// cuando un proxy entra en cola y queda con su resultado (listo, cancelado o fallido) hasta que se limpia.
/// </summary>
public sealed class ProxyJobList
{
    private readonly List<JobRow> _rows = [];
    private readonly Dictionary<string, OperationProgress> _operations = new(StringComparer.OrdinalIgnoreCase);

    private readonly UiText _text;

    public ProxyJobList() : this(JobsText.Spanish)
    {
    }

    internal ProxyJobList(UiText text) => _text = text;

    public IReadOnlyList<JobRow> Rows => _rows;

    public int ActiveCount => _rows.Count(r => r.IsActive);

    /// <summary>Incorpora un estado; <c>true</c> si cambió alguna fila.</summary>
    public bool Apply(ProxyStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        int index = _rows.FindIndex(r => string.Equals(r.SourcePath, status.SourcePath, StringComparison.OrdinalIgnoreCase));
        bool tracked = index >= 0;
        JobRow? row = status.State switch
        {
            ProxyState.Queued => QueuedRow(status),
            ProxyState.Generating => Row(status, JobsText.Generating(_text, status), status.Progress, active: true, operation: Operation(status, status.Progress, null)),
            ProxyState.Failed => Row(status, JobsText.Format(_text, "Proxy.Failed",
                status.Message ?? JobsText.Get(_text, "Proxy.UnknownError")), 0, error: true),
            ProxyState.Ready when tracked => Row(status, JobsText.Get(_text, "Proxy.Ready"), 1),
            ProxyState.Unavailable when tracked => Row(status, status.Message is { } detail
                ? JobsText.Format(_text, "Proxy.UnavailableDetail", detail)
                : JobsText.Get(_text, "Proxy.Unavailable"), 0, error: true),
            _ when tracked && _rows[index].IsActive => Row(status, JobsText.Get(_text, "Proxy.Cancelled"), 0),
            _ => null,
        };

        if (row is null || (tracked && row == _rows[index]))
        {
            return false;
        }

        if (tracked)
        {
            _rows[index] = row;
        }
        else
        {
            _rows.Add(row);
        }

        return true;
    }

    /// <summary>Quita las filas terminadas; <c>true</c> si quitó alguna.</summary>
    public bool ClearFinished()
    {
        foreach (JobRow row in _rows.Where(r => !r.IsActive))
        {
            _operations.Remove(row.SourcePath);
        }

        return _rows.RemoveAll(r => !r.IsActive) > 0;
    }

    private static JobRow Row(ProxyStatus status, string text, double progress, bool active = false, bool error = false, OperationProgress? operation = null) =>
        new(status.SourcePath, Path.GetFileName(status.SourcePath), text, Math.Clamp(progress, 0, 1), active, error, operation);

    private OperationProgress Operation(ProxyStatus status, double? fraction, string? message)
    {
        bool queued = status.State == ProxyState.Queued;
        if (!_operations.TryGetValue(status.SourcePath, out OperationProgress? operation))
        {
            operation = new OperationProgress();
            _operations[status.SourcePath] = operation;
        }

        operation.Report(fraction, message);
        operation.SetWaiting(queued);
        return operation;
    }

    private JobRow QueuedRow(ProxyStatus status)
    {
        string label = JobsText.Get(_text, "Proxy.Queued");
        return Row(status, label, 0, active: true, operation: Operation(status, null, label));
    }
}
