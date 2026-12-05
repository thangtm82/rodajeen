using Rodaje.App.Localization;
using Rodaje.App.Services.Collab;
using Rodaje.App.Services.Operations;
using Rodaje.App.Views.Export;
using Rodaje.Core.Tests.Model;
using Rodaje.Core.Timing;
using Rodaje.Export;

namespace Rodaje.App.Tests.Collab;

public sealed class CollabExportLocalizationTests
{
    [Theory]
    [InlineData("en", "Export here", "29.97 fps", "exports folder", "Ask the host for the file")]
    [InlineData("es", "Exportar aquí", "29,97 fps", "carpeta de exportaciones", "Pídele el archivo")]
    public void ApprovalAndCompletionShowWhereTheOutputStays(
        string locale, string confirm, string fps, string folder, string requestFile)
    {
        var ui = new CollabExportText(new UiText(locale));
        const string name = "Tấm bia bạc {0}.mp4";
        const string alias = "Khách {1}";
        var sequence = ModelSamples.ValidProject().FindSequence("s1")!;
        var settings = ExportPresets.YouTube1080p.Settings;
        settings = settings with { Video = settings.Video! with { FrameRate = new Rational(30000, 1001) } };
        var range = new ExportRange(Time.FromSeconds(8), Time.FromSeconds(12));
        string detail = ExportShareHost.Describe(name, settings, sequence, range, ui);
        string message = ui.Approval(new HostExportApproval(alias, detail));

        Assert.Equal(confirm, ui.Get("Approval.Confirm"));
        Assert.Contains(folder, message);
        Assert.Contains(alias, message);
        Assert.Contains(name, message);
        Assert.Contains(fps, message);
        Assert.Contains(ExportRanges.Clock(range.Duration), message);
        Assert.Contains(requestFile, ui.Format("Success.Named", name));
        Assert.Contains(name, ui.Format("Success.Named", name));

        var id = Guid.NewGuid().ToString("N");
        var wire = ExportShareMessages.MakeAsk(id, "s1", name, settings, range);
        Assert.Equal(new[] { "tipo", "id", "nombre", "secuencia", "ajustes", "rango" },
            wire.EnumerateObject().Select(p => p.Name));
        Assert.True(ExportShareMessages.TryParseAsk(wire, out string received, out var ask, out _));
        Assert.Equal(id, received);
        Assert.Equal(name, ask!.FileName);
        Assert.Equal("s1", ask.SequenceId);
        Assert.Equal(range, ask.Range);
        Assert.Equal(settings.Video!.FrameRate, ask.Settings.Video!.FrameRate);
        Assert.Equal(name, ExportShareMessages.ReadDone(ExportShareMessages.MakeDone(id, name)));
    }

    [Theory]
    [InlineData("en", "Waiting for the room host to approve", "In the host’s export queue", "Pass 1 of 2", "Host status:")]
    [InlineData("es", "Pidiendo permiso a quien hospeda", "En la cola de exportaciones", "Pasada 1 de 2", "Estado en el anfitrión:")]
    public void GuestStagesPreserveProgressAndTreatUnknownPeerTextAsDetails(
        string locale, string approval, string queued, string pass, string rawLabel)
    {
        var ui = new CollabExportText(new UiText(locale));
        var progress = new OperationProgress();
        ui.WaitingForApproval(progress);
        Assert.Equal(1, progress.Snapshot().Phase);
        Assert.Contains(approval, progress.Snapshot().PhaseText);
        Assert.True(progress.Snapshot().CanCancel);

        const string legacyQueue = "En la cola de exportaciones";
        var wire = ExportShareMessages.MakeProgress("id", legacyQueue, waiting: true, fraction: null);
        var queueUpdate = ExportShareMessages.ReadProgress(wire);
        Assert.Equal(legacyQueue, queueUpdate.Phase);
        Assert.True(queueUpdate.Waiting);
        ui.Report(progress, queueUpdate.Fraction, queueUpdate.Phase, queueUpdate.Waiting);
        Assert.Equal(2, progress.Snapshot().Phase);
        Assert.Equal(queued, progress.Snapshot().Message);
        Assert.Null(progress.Snapshot().Fraction);

        ui.Report(progress, 0.4, "Pasada 1 de 2", false);
        Assert.Equal(pass, progress.Snapshot().Message);
        Assert.Equal(0.4, progress.Snapshot().Fraction);
        const string futureStatus = "Đang chuẩn bị {0}";
        ui.Report(progress, 0.5, futureStatus, false);
        Assert.Equal(rawLabel + " " + futureStatus, progress.Snapshot().Message);
        Assert.Equal(0.5, progress.Snapshot().Fraction);
    }

    [Theory]
    [InlineData("en", "declined", "View-only", "Details:")]
    [InlineData("es", "no aceptó", "solo mirar", "Detalles:")]
    public void GuestErrorsTranslateKnownReasonsAndKeepSeparateRawDiagnostics(
        string locale, string declined, string viewOnly, string details)
    {
        var ui = new CollabExportText(new UiText(locale));
        const string rejection = "Quien hospeda la sala no aceptó la exportación.";
        var (raw, code) = ExportShareMessages.ReadError(ExportShareMessages.MakeError("id", rejection, "rechazada"));
        var exception = new CollabException(raw) { Caption = ui.RemoteError(code, raw) };
        Assert.Equal("rechazada", code);
        Assert.Equal(rejection, exception.Message);
        Assert.Contains(declined, ui.Error(exception));
        Assert.Contains(viewOnly, ui.Error(new CollabException("raw") { Caption = ui.RemoteError("rol", "") }));

        const string diagnostic = "Có lỗi {0}";
        foreach (string reason in new[] { "invalida", "ocupado", "ajustes", "error", "future-reason" })
        {
            var caption = ui.RemoteError(reason, diagnostic);
            Assert.Contains(details + " " + diagnostic, ui.Error(new CollabException(diagnostic) { Caption = caption }));
        }
    }
}
