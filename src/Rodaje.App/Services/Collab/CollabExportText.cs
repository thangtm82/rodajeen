using System.Globalization;
using Rodaje.App.Localization;
using Rodaje.App.Services.Operations;
using Rodaje.App.Views.Export;
using Rodaje.Export;

namespace Rodaje.App.Services.Collab;

/// <summary>Display only. Older peers keep the original Spanish wire text and reason IDs.</summary>
internal sealed class CollabExportText(UiText text)
{
    private readonly CollabText _room = new(text);

    internal static CollabExportText Current => new(UiText.Current);

    internal string Get(string key) => _room.Get("Export." + key);

    internal string Format(string key, params object[] args) => _room.Format("Export." + key, args);

    internal string Approval(HostExportApproval request) => Format("Approval.Message", request.Alias, request.Detail);

    internal string Error(CollabException error) => _room.Error(error);

    internal string FrameRate(double fps) => ExportDialogText.Number(text, fps, 3);

    internal CollabCaption Closed(RoomState state) => state.Problem is { Length: > 0 } problem
        ? new("Export.Error.WithDetails", Get("Error.RoomClosed"), state.ProblemCaption.Display(_room, problem))
        : new("Export.Error.RoomClosed");

    internal CollabCaption RemoteError(string reason, string detail)
    {
        string key = "Export.Error." + (reason switch
        {
            "rol" => "ViewOnly",
            "rechazada" => "Declined",
            "cancelada-anfitrion" => "HostCanceled",
            "invalida" => "InvalidRequest",
            "ocupado" => "Busy",
            "ajustes" => "Settings",
            "secuencia" => "SequenceMissing",
            _ => "Failed",
        });

        // Detailed rejection/encoder errors have no finer-grained wire code. Keep that text as data.
        return reason is "rol" or "rechazada" or "secuencia" || detail.Length == 0
            ? new(key)
            : new("Export.Error.WithDetails", _room.Get(key), detail);
    }

    internal void WaitingForApproval(OperationProgress progress)
    {
        string label = Get("WaitingForApproval");
        progress.SetCancellable(true);
        progress.SetWaiting(true);
        progress.Report(null, label);
        progress.SetPhase(1, 2, label);
    }

    internal void Report(OperationProgress progress, double? fraction, string phase, bool waiting)
    {
        progress.Pulse();
        progress.SetWaiting(waiting);
        progress.SetPhase(2, 2, Get("OnHost"));
        if (phase.Length > 0 || fraction is not null)
        {
            progress.Report(fraction, phase.Length > 0 ? ProgressPhase(phase, waiting) : null);
        }
    }

    private string ProgressPhase(string phase, bool waiting)
    {
        if (waiting && (phase is "En la cola de exportaciones" or "En espera"))
        {
            return Get("Queued");
        }

        // Recognize the original app's stage labels without changing the protocol or interpreting arbitrary peer text.
        ExportJobState? state = phase switch
        {
            "Preparando" => ExportJobState.Preparing,
            "Midiendo la sonoridad" => ExportJobState.MeasuringLoudness,
            "Mezclando el audio" => ExportJobState.MixingAudio,
            "Midiendo MaxCLL/MaxFALL" => ExportJobState.MeasuringLight,
            "Exportando" => ExportJobState.Encoding,
            "Cerrando el archivo" => ExportJobState.Finalizing,
            _ => null,
        };
        if (state is { } stage)
        {
            return ExportJobsText.State(text, default(ExportProgress) with { State = stage });
        }

        string[] words = phase.Split(' ');
        if (words is ["Pasada", var current, "de", var total]
            && int.TryParse(current, NumberStyles.None, CultureInfo.InvariantCulture, out int pass)
            && int.TryParse(total, NumberStyles.None, CultureInfo.InvariantCulture, out int passes)
            && pass > 0 && passes > 1 && pass <= passes)
        {
            return text.Format("Export.Jobs.Pass", pass, passes);
        }

        return Format("RemotePhase", phase);
    }
}
