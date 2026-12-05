using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Modules;
using Rodaje.App.Views.Analysis;
using Rodaje.App.Views.Vision;
using Rodaje.Core.Commands;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;

namespace Rodaje.App.Tests.TimelineLogic;

public sealed class VisionLocalizationTests
{
    [Theory]
    [InlineData("en", "1:1 · square", "82%", "1 keyframe", "sequence to 9:16", "Starting the module…", "Canceling…")]
    [InlineData("es", "1:1 · cuadrado", "82 %", "1 keyframe", "proyecto pasó a 9:16", "Iniciando el módulo…", "Cancelando…")]
    public void DialogTextKeepsRatiosAndPlanButLocalizesCoverage(string language, string square, string percent, string keys,
        string resized, string starting, string cancelling)
    {
        var ui = new VisionText(new UiText(language));
        var aspects = ui.Aspects;
        Assert.Equal([(9, 16), (1, 1), (4, 5)], aspects.Select(a => (a.Width, a.Height)));
        Assert.Equal(square, aspects[1].Label);
        var plan = new ReframePlan([new ReframeKey(1, 0.5, 0.5, 1)], .82, 12);
        Assert.Contains(percent, ui.ReframePreview(plan));
        Assert.Contains(keys, ui.ReframePreview(plan with { Inside = double.NaN }));
        Assert.DoesNotContain(percent, ui.ReframePreview(plan with { Inside = double.NaN }));
        Assert.Contains(resized, ui.ReframeDone(1, 1080, 1920, reshape: true));
        Assert.DoesNotContain(resized, ui.ReframeDone(1, 1080, 1920, reshape: false));
        string req = VisionTools.PlanRequest((double)aspects[0].Width / aspects[0].Height, 640, 360, [(1.5, [])], .5);
        Assert.Contains("\"aspecto\":0.5625", req);
        Assert.Contains("\"suavizado\":0.5", req);
        Assert.Equal(new ModuleActivityView(starting, 0, true), ui.Describe(null, false, "Raw"));
        Assert.Equal(new ModuleActivityView(cancelling, 0, true), ui.Describe(null, true, "Raw"));
    }

    [Theory]
    [InlineData("en", "Track “Tấm bia {0}” is locked.", "A freeze frame", "1 clip ready; 3 skipped.", "Remove background")]
    [InlineData("es", "La pista «Tấm bia {0}» está bloqueada:", "Un fotograma congelado", "1 clip listo; 3 sin hacer.", "Quitar fondo")]
    public void SelectionAndPartialSuccessKeepDataAndCanonicalHistory(string language, string locked, string frozen, string summary, string history)
    {
        var locale = new UiText(language);
        var ui = new VisionText(locale);
        var clip = new Clip { Id = "video", MediaId = "m", Start = Time.Zero, SourceIn = Time.Zero, SourceOut = Time.FromSeconds(2) };
        var still = new Clip { Id = "frozen", MediaId = "m", Start = Time.FromSeconds(3), SourceIn = Time.Zero,
            SourceOut = Time.FromSeconds(2), Speed = new ClipSpeed { Freeze = true } };
        var track = new Track { Id = "v1", Kind = TrackKind.Video, Name = "Tấm bia {0}", Locked = true };
        track.Clips.Add(clip);
        track.Clips.Add(still);
        var sequence = new Sequence { Id = "s" };
        sequence.VideoTracks.Add(track);
        var project = new Project();
        project.Sequences.Add(sequence);
        project.Media.Add(new MediaRef { Id = "m", Name = "Tệp {1}.mp4", HasVideo = true, Width = 1080, Height = 1920, FrameRate = new Rational(25, 1) });
        (IReadOnlyList<Clip> clips, IReadOnlyList<string> reasons) = QuickTools.VideoTargets(project, sequence, [clip.Id, still.Id], true, locale);
        Assert.Empty(clips);
        Assert.StartsWith(locked, reasons[0], StringComparison.Ordinal);
        Assert.StartsWith(frozen, reasons[1], StringComparison.Ordinal);
        QuickToolState state = QuickTools.State(QuickTools.RemoveBackground, project, sequence, [clip.Id], false, true, false, locale);
        Assert.False(state.Available);
        Assert.Equal(reasons[0], state.Reason);
        string report = ui.MatteSummary(1, [reasons[0], reasons[1], reasons[0]]);
        Assert.StartsWith(summary, report, StringComparison.Ordinal);
        Assert.Contains("Tấm bia {0}", report);
        Assert.Contains("(2 clips)", report);
        Assert.Contains("Tệp {1}.mp4", ui.Format("RemoveJob", "Tệp {1}.mp4"));

        var command = new CompositeCommand("Quitar fondo", []) { HistoryLabelId = "VisionRemoveBackground" };
        Assert.Equal("Quitar fondo", command.Description);
        Assert.Equal(history, HistoryText.CommandCaption(command).Display(locale, command.Description));
    }
}
