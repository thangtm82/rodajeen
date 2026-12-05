using Microsoft.UI;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Crashes;
using Rodaje.App.Services.Shortcuts;
using Rodaje.App.Services.Settings;
using Rodaje.App.Shell;
using Rodaje.Core.Editing;
using Rodaje.Core.Model;
using Rodaje.Core.Serialization;

namespace Rodaje.App.Views.Subtitles;

/// <summary>
/// «Importar subtítulos...» y «Exportar subtítulos...» (SRT y WebVTT), en Archivo y en el menú de la cabecera de una
/// pista de subtítulos. Sin atajo por omisión.
/// </summary>
internal static partial class SubtitleFileCommands
{
    public const string ImportId = SubtitleShortcuts.Import;
    public const string ExportId = SubtitleShortcuts.Export;
    private static readonly (string Name, string Spec) Srt = ("SubRip (*.srt)", "*.srt");
    private static readonly (string Name, string Spec) Vtt = ("WebVTT (*.vtt)", "*.vtt");

    public static IDisposable Bind(ShortcutRouter router, EditorServices services)
    {
        ArgumentNullException.ThrowIfNull(router);
        ArgumentNullException.ThrowIfNull(services);
        services.ShortcutRegistry.RegisterRange(SubtitleShortcuts.Catalog);
        var ui = new SubtitleFileText(UiText.Current);
        IDisposable import = router.Bind(ImportId, () => UiTask.Run(Guard(services, ui, importing: true, () => ImportAsync(services, ui))));
        IDisposable export = router.Bind(ExportId, () => UiTask.Run(Guard(services, ui, importing: false, () => ExportAsync(services, ui, null))));
        return new Bindings(import, export);
    }

    /// <summary>Exportar una pista concreta (menú de su cabecera).</summary>
    public static void ExportTrack(EditorServices services, string trackId)
    {
        var ui = new SubtitleFileText(UiText.Current);
        UiTask.Run(Guard(services, ui, importing: false, () => ExportAsync(services, ui, trackId)));
    }

    private static async Task Guard(EditorServices services, SubtitleFileText ui, bool importing, Func<Task> run)
    {
        try
        {
            await run();
        }
#pragma warning disable CA1031 // Un archivo ilegible o una carpeta sin permiso no deben cerrar la app: se avisa.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            services.Session.Notify(NotificationSeverity.Error, ui.Get(importing ? "ImportTitle" : "ExportTitle"), ui.Failure(importing, ex));
        }
    }

    private static async Task ImportAsync(EditorServices services, SubtitleFileText ui)
    {
        string title = ui.Get("ImportTitle");
        IReadOnlyList<string> picked = FileDialogs.Open(Owner(services), title, multiple: false,
            FileDialogFolderPolicy.OpenFolder(services.Settings.Current), ui.Both, FileDialogs.AllFilter);
        FileDialogFolderPolicy.RememberOpen(services.Settings.Current, picked.Count > 0 ? picked[0] : null);
        if (picked.Count == 0)
        {
            return;
        }

        string path = picked[0];
        SubtitleFileContent? content = await Task.Run(() => SubtitleFiles.ReadWithinLimit(path));
        EditorSession session = services.Session;
        if (content is null)
        {
            session.Notify(NotificationSeverity.Error, title, ui.TooLarge(path));
            return;
        }

        if (content.Cues.Count == 0)
        {
            session.Notify(NotificationSeverity.Warning, title, ui.NoReadableCues(path, content.Skipped));
            return;
        }

        int count = session.ImportSubtitles(content.Cues, Path.GetFileNameWithoutExtension(path));
        if (count > 0)
        {
            session.Notify(NotificationSeverity.Success, title,
                ui.Imported(count, content.Skipped), new NotificationAction(ui.Get("Undo"), () => session.Undo()));
        }
    }

    private static Task ExportAsync(EditorServices services, SubtitleFileText ui, string? trackId)
    {
        string title = ui.Get("ExportTitle");
        EditorSession session = services.Session;
        if (session.SubtitleTrackToExport(trackId) is not { } track)
        {
            session.Notify(NotificationSeverity.Informational, title, ui.Get("NothingToExport"));
            return Task.CompletedTask;
        }

        IReadOnlyList<SubtitleCue> cues = SubtitleEdits.CuesOf(track);
        string suggested = SubtitleFiles.SuggestedFileName(session.ProjectName, track.Name);
        string? path = FileDialogs.Save(Owner(services), title, suggested, "srt",
            services.Settings.Current.LastProjectFolder, Srt, Vtt);
        if (path is null)
        {
            return Task.CompletedTask;
        }

        SubtitleFiles.Write(path, cues);
        session.Notify(NotificationSeverity.Success, title, ui.Exported(cues.Count, track.Name, path));
        return Task.CompletedTask;
    }

    private static nint Owner(EditorServices services) =>
        services.Shell.XamlRoot?.ContentIslandEnvironment is { } environment ? Win32Interop.GetWindowFromWindowId(environment.AppWindowId) : 0;

    private sealed partial class Bindings(IDisposable a, IDisposable b) : IDisposable
    {
        public void Dispose()
        {
            a.Dispose();
            b.Dispose();
        }
    }
}
