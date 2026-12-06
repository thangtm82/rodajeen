using Rodaje.App.Diagnostics;
using Rodaje.App.Services;
using Rodaje.App.Services.Format;
using Rodaje.App.Views.Export;
using Rodaje.Core.Editing;
using Rodaje.Core.Timing;
using Rodaje.Export;
using Rodaje.Media.Export;

namespace Rodaje.App.Shell;

internal static partial class SelfTestRun
{
    private const string PreviewExportVariable = "RODAJE_PREVIEW_EXPORT_SMOKE";

    /// <summary>A narrow Windows AOT smoke for the internal preview, using the actual app export queue.</summary>
    private static async Task PreviewExportAsync(MainWindow window, Metrics metrics)
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RODAJE_DATOS")) ||
            window.Exports.Runner.IsSimulation)
        {
            throw new InvalidOperationException("Preview export requires an isolated data directory and the real exporter.");
        }

        EditorSession session = window.Session;
        if (session.Sequence.Duration < Time.FromSeconds(2.5) ||
            !session.ChangeFormat(1080, 1920, Rational.Fps30, ClipFit.Fill))
        {
            throw new InvalidOperationException("Preview export requires a source clip of at least 2.5 seconds.");
        }

        SubtitleCue[] cues =
        [
            new(Time.FromSeconds(0.1), Time.FromSeconds(0.25), "Outside the range"),
            new(Time.FromSeconds(0.5), Time.FromSeconds(1.5), "Tấm bia bạc"),
            new(Time.FromSeconds(1.5), Time.FromSeconds(2.5), "Un regalo extraño"),
        ];
        if (session.ImportSubtitles(cues, "Dự án") != cues.Length)
        {
            throw new InvalidOperationException("Could not add the three synthetic captions.");
        }

        window.ShowPage(ShellPage.Export);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (window.ExportPage?.Model is null && watch.Elapsed < TimeSpan.FromSeconds(75))
        {
            await Task.Delay(100);
        }

        ExportDialogModel model = window.ExportPage?.Model
            ?? throw new InvalidOperationException("Preview export did not load the editor's export model.");
        model.SelectPreset(ExportPresets.Vertical.Id);
        model.Update(settings => settings with { Subtitles = SubtitleExport.Embedded });
        string path = Path.Combine(AppDataPaths.Root, "preview-captioned.mp4");
        if (File.Exists(path) || !model.HasSubtitles || !model.AllowsSoftSubtitles || model.OutputSize != (1080, 1920))
        {
            throw new InvalidOperationException("The preview preset must offer embedded 1080×1920 MP4 captions and a fresh output path.");
        }

        model.SetOutputPath(path);
        var range = new ExportRange(Time.FromSeconds(1), Time.FromSeconds(2));
        ExportRequest request = model.CreatePreviewRequest(session.Project.Clone(), session.SequenceId, null, range: range);
        if (request.Settings.Subtitles != SubtitleExport.Embedded || request.Settings.Video is null || request.Settings.Audio is null)
        {
            throw new InvalidOperationException("This preview requires video, audio and a selectable subtitle track.");
        }

        window.ClosePage();
        ExportEntry job = window.Exports.Enqueue(request);
        watch.Restart();
        while (!job.IsFinished && watch.Elapsed < TimeSpan.FromSeconds(100))
        {
            await Task.Delay(100);
        }

        if (job.Progress.State != ExportJobState.Completed || !File.Exists(path))
        {
            throw new InvalidOperationException($"Preview export failed: {job.Progress.State}. {job.Failure?.Message}");
        }

        window.Exports.Remove(job);
        metrics.Note("preview-export: real MP4 completed");
    }
}
