using Rodaje.Analysis.Video;
using Rodaje.App.Services;
using Rodaje.App.Localization;
using Rodaje.App.Services.LongActions;
using Rodaje.Core.Model;
using Rodaje.Media;

namespace Rodaje.App.Views.Analysis;

/// <summary>
/// «Color automático» y «Balance de blancos automático»: miden el color de unos cuadros de cada clip elegido y ajustan su
/// efecto de color, todos en un paso del historial; el resultado se ve en el visor y el aviso trae «Deshacer». Si no se puede medir (el
/// archivo del medio falta o no se lee), avisa con el texto del error, ya escrito para el usuario, como «Seguir»: el aviso
/// genérico de <see cref="LongActionService"/> queda para los fallos inesperados.
/// </summary>
internal static class AutoColorAction
{
    public static async Task RunAsync(EditorSession session, bool levels, LongActionScope scope, UiText? locale = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(scope);
        locale ??= UiText.Current;
        var text = new ColorAnalysisText(locale);
        string title = text.Title(levels);
        (IReadOnlyList<Clip> clips, IReadOnlyList<string> locked) = QuickTools.VideoTargets(session.Project, session.Sequence, session.SelectedClipIds, vision: false, visionText: locale);
        if (clips.Count == 0)
        {
            session.Notify(NotificationSeverity.Informational, title, locked is [var why, ..] ? why : locale.Get("Analysis.Quick.ChooseVideo"));
            return;
        }

        bool single = clips.Count + locked.Count == 1;
        var skipped = new List<string>(locked);
        var measured = new List<(string ClipId, ColorSettings Settings)>();
        for (int i = 0; i < clips.Count; i++)
        {
            int index = i;
            Clip clip = clips[i];
            string? mediaPath = session.Project.FindMedia(clip.MediaId)?.Path;
            scope.Report((double)i / clips.Count, text.Progress(i, clips.Count, single));
            try
            {
                ColorEstimate estimate = await ClipVideoSource.AnalyzeColorAsync(session, clip,
                    single ? scope.Progress : new Progress<double>(p => scope.Report((index + p) / clips.Count)), scope.Token, text);
                measured.Add((clip.Id, levels ? AutoColor.Auto(estimate) : AutoColor.WhiteBalance(estimate)));
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or MediaException)
            {
                // Un clip que no se puede medir no detiene a los demás: se cuenta al final.
                skipped.Add(text.Failure(ex, mediaPath));
            }
        }

        var (step, count) = VideoAnalysisEdits.ColorBatch(session.Sequence, measured, levels);
        if (step is null)
        {
            if (skipped.Count > 0)
            {
                session.Notify(NotificationSeverity.Warning, title, text.Summary(0, skipped));
            }

            return;
        }

        if (!session.Execute(step))
        {
            return;
        }

        string message = single ? text.Result(measured[0].Settings, levels) : text.Summary(count, skipped);
        session.Notify(NotificationSeverity.Success, title, message, new NotificationAction(text.Get("Undo"), () => session.Undo()));
    }
}
