using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.LongActions;
using Rodaje.App.Services.Modules;
using Rodaje.App.Services.Operations;
using Rodaje.App.Tests.Support;
using Rodaje.Core.Model;
using Rodaje.Modules.Protocol;

namespace Rodaje.App.Tests.Localization;

public sealed class AiJobLocalizationTests
{
    [Theory]
    [InlineData("en", "Waiting for a CPU slot", "Waiting for video memory", "Starting the module…", "Processing…", "Cancelling…", "Cancelled", "Cancel Tấm bia bạc", "Completed", "Failed")]
    [InlineData("es", "Esperando la CPU", "Esperando memoria de video", "Iniciando el módulo…", "Procesando…", "Cancelando…", "Cancelado", "Cancelar Tấm bia bạc", "Terminado", "Falló")]
    public void TwoJobRowsKeepIndependentCancellationAndPreserveProducerText(
        string locale, string cpu, string video, string starting, string processing,
        string cancelling, string cancelled, string cancelButtonName, string completed, string failed)
    {
        var text = new UiText(locale);
        var list = new ModuleJobList(null, text);
        ModuleJob first = list.Add("Tấm bia bạc", "Módulo visión");
        ModuleJob second = list.Add("Another title", "Módulo visión");
        const string external = "Mô-đun {0}: đang xử lý";

        var dialog = new ModuleDialogActivity(text);
        Assert.Equal(starting, dialog.Current(null, false).Snapshot().Message);
        Assert.Equal(cancelling, dialog.Current(null, true).Snapshot().Message);
        dialog.Restart();
        Assert.Equal(starting, dialog.Current(null, false).Snapshot().Message);
        foreach ((string key, string expected) in new[] { ("WaitingCpu", cpu), ("WaitingVram", video), ("Starting", starting) })
        {
            first.SetWaiting(ModuleJobText.Get(text, key));
            Assert.Equal(expected, first.Operation.Snapshot().Message);
            Assert.Null(first.Operation.Snapshot().Fraction);
        }

        first.SetRunning();
        second.SetRunning();
        Assert.Equal(processing, first.Operation.Snapshot().Message);
        first.Report(0.5, external);
        second.Report(0.25, external);
        Assert.Equal(external, first.Operation.Snapshot().Message);
        Assert.Equal(cancelButtonName, ModuleJobText.CancelName(text, first.Title));
        Assert.Equal("Módulo visión", first.ModuleName);

        first.Cancel();
        first.Report(0.75, "late progress");
        OperationSnapshot waiting = first.Operation.Snapshot();
        Assert.Equal(cancelling, OperationDisplayText.For(text, waiting, includeMessage: true).Main);
        Assert.Null(waiting.Fraction);
        Assert.False(waiting.CanCancel);
        Assert.True(waiting.IsCancelling);
        Assert.True(first.Token.IsCancellationRequested);
        Assert.False(second.Token.IsCancellationRequested);
        Assert.Equal(2, list.ActiveCount);

        first.Finish(ModuleJobState.Cancelled);
        Assert.Equal(cancelled, ModuleJobText.Finished(text, first));
        list.ClearFinished();
        Assert.Same(second, Assert.Single(list.Jobs));
        Assert.Equal(0.25, second.Operation.Snapshot().Fraction);
        second.Finish(ModuleJobState.Completed);
        Assert.Equal(completed, ModuleJobText.Finished(text, second));

        ModuleJob third = list.Add("Third", "Módulo visión");
        third.Finish(ModuleJobState.Failed);
        Assert.Equal(failed, ModuleJobText.Finished(text, third));
        ModuleJob fourth = list.Add("Fourth", "Módulo visión");
        fourth.Finish(ModuleJobState.Failed, external);
        Assert.Equal(external, ModuleJobText.Finished(text, fourth));
    }

    [Theory]
    [InlineData("en", "“Visión Á” could not finish: ", "The project was not changed.")]
    [InlineData("es", "«Visión Á» no pudo terminar: ", "El proyecto no cambió.")]
    public void FriendlyFailureWrapsTheOriginalDiagnostic(string locale, string prefix, string suffix)
    {
        var text = new UiText(locale);
        var module = new ModuleDescriptor("vision", "Visión Á", "1.0.0", "fixture", "fixture", [], 0, null, ModuleOrigin.Installed);
        const string diagnostic = "Tệp {0}: không đọc được";
        var error = new ModuleException("fixture", diagnostic);
        Assert.Equal(prefix + diagnostic + " " + suffix, ModuleManager.Friendly(module, error, text));
        Assert.Equal(diagnostic, error.Message);
        Assert.Equal("fixture", error.Code);
    }

    [Theory]
    [InlineData("en", "In progress…", "Tấm bia bạc: in progress", "Cancelled.", "Cancelling…")]
    [InlineData("es", "En marcha…", "Tấm bia bạc: en marcha", "Cancelado.", "Cancelando…")]
    public void ShellAndOperationShareTheSelectedLocale(string locale, string ongoing, string announcement, string cancelled, string cancelling) =>
        UiThread.Run(async () =>
        {
            var text = new UiText(locale);
            const string title = "Tấm bia bạc";
            Assert.Equal(ongoing, LongActionText.Progress(text, ""));
            Assert.Equal("Mô-đun {0}", LongActionText.Progress(text, "Mô-đun {0}"));
            Assert.Equal(announcement, LongActionText.Started(text, title));
            var session = new EditorSession(new FakePlayback(), new FakeProber(), new FakeDialogs(), new SequentialIdGenerator());
            var actions = new LongActionService(session, null, text);
            var notices = new List<EditorNotification>();
            session.Notified += (_, notice) => notices.Add(notice);
            var confirmed = new TaskCompletionSource();
            var work = actions.RunAsync("subtitles.auto", title, async scope =>
            {
                await confirmed.Task;
                scope.Token.ThrowIfCancellationRequested();
            }, canCancel: true);
            Assert.True(actions.Cancel("subtitles.auto"));
            Assert.Equal(cancelling, actions.Current!.Message);
            Assert.Null(actions.Current.Operation!.Snapshot().Fraction);
            confirmed.SetResult();
            Assert.True(await work);
            Assert.Equal((title, cancelled), (Assert.Single(notices).Title, notices[0].Message));
        });
}
