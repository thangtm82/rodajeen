using Rodaje.Analysis.Video;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Views.Analysis;
using Rodaje.Core.Commands;
using Rodaje.Core.Model;
using Rodaje.Core.Serialization;
using Rodaje.Core.Timing;
using C = Rodaje.Core.Model.BuiltInEffects.ColorParameters;
using S = Rodaje.Core.Model.BuiltInEffects;

namespace Rodaje.App.Tests.Analysis;

public sealed class AutoColorLocalizationTests
{
    [Theory]
    [InlineData("en", true, "Auto color", "Color automático", "+0.25 EV", "contrast +40%")]
    [InlineData("es", true, "Color automático", "Color automático", "+0,25 EV", "contraste +40 %")]
    [InlineData("en", false, "Auto white balance", "Balance de blancos automático", "+0.25 EV", "contrast")]
    [InlineData("es", false, "Balance de blancos automático", "Balance de blancos automático", "+0,25 EV", "contraste")]
    public void TwoClipsPreserveTheirOwnCorrectionAndUndoInOneStep(
        string language, bool levels, string title, string canonical, string exposure, string contrast)
    {
        var existing = new EffectInstance { Id = "active", Type = S.Color };
        foreach (string key in new[] { C.Temperature, C.Tint, C.Exposure, C.Contrast, C.Saturation })
        {
            existing.Parameters[key] = new Parameter { Value = 0.1, Keyframes = [new Keyframe(Time.FromSeconds(1), 0.4)] };
        }

        var first = new Clip
        {
            Id = "first", MediaId = "m", SourceIn = Time.FromSeconds(1), SourceOut = Time.FromSeconds(3),
            Effects = [new EffectInstance { Id = "disabled", Type = S.Color, Enabled = false }, existing],
        };
        var second = new Clip
        {
            Id = "second", MediaId = "m", Start = Time.FromSeconds(2), SourceIn = Time.FromSeconds(4), SourceOut = Time.FromSeconds(6),
        };
        var sequence = new Sequence
        {
            Id = "s", VideoTracks = [new Track { Id = "v", Kind = TrackKind.Video, Clips = [first, second] }],
        };
        var project = new Project
        {
            Id = "p", Sequences = [sequence],
            Media = [new MediaRef { Id = "m", Name = "Ánh sáng {0}.mp4", HasVideo = true, Duration = Time.FromSeconds(8), FrameRate = Rational.Fps30 }],
        };
        var ui = new UiText(language);
        var text = new ColorAnalysisText(ui);
        string display = text.Result(new ColorSettings(0.25, 0.40, -0.22, 0.15), levels);
        Assert.Contains(exposure, display, StringComparison.Ordinal);
        if (levels)
        {
            Assert.Contains(contrast, display, StringComparison.Ordinal);
        }
        else
        {
            Assert.DoesNotContain(contrast, display, StringComparison.Ordinal);
        }

        const string raw = "Probe failed: Ánh sáng {0}.mp4";
        string failure = text.Failure(new IOException(raw), "Ánh sáng {0}.mp4");
        Assert.Contains(raw, text.Summary(1, [failure, failure]), StringComparison.Ordinal);
        Assert.Contains("(2 clips)", text.Summary(1, [failure, failure]), StringComparison.Ordinal);
        Assert.Equal(title, text.Title(levels));

        ColorEstimate a = new(0.8, 1, 1.15, 0.15, 0.45, 0.65);
        ColorEstimate b = new(1.2, 1, 0.75, 0.25, 0.5, 0.75);
        ColorSettings settingsA = levels ? AutoColor.Auto(a) : AutoColor.WhiteBalance(a);
        ColorSettings settingsB = levels ? AutoColor.Auto(b) : AutoColor.WhiteBalance(b);
        Assert.NotEqual(settingsA, settingsB);
        string before = ProjectSerializer.Serialize(project);
        var undo = new UndoStack(project);
        var (step, count) = VideoAnalysisEdits.ColorBatch(sequence, [(first.Id, settingsA), (second.Id, settingsB)], levels);
        CompositeCommand batch = Assert.IsType<CompositeCommand>(step);
        Assert.Equal(2, count);
        Assert.Equal(canonical, batch.Description);
        Assert.Equal(title, HistoryText.CommandCaption(batch).Display(ui, batch.Description));
        Assert.Equal(title, HistoryText.CommandCaption(batch.Commands[0]).Display(ui, batch.Commands[0].Description));
        undo.Execute(batch);
        Assert.False(sequence.GetClip(first.Id).Clip.Effects[0].Enabled);
        EffectInstance afterFirst = sequence.GetClip(first.Id).Clip.Effects[1];
        EffectInstance afterSecond = Assert.Single(sequence.GetClip(second.Id).Clip.Effects);
        Assert.Equal("active", afterFirst.Id);
        Assert.Equal(settingsA.Temperature, afterFirst.Parameters[C.Temperature].Value);
        Assert.Equal(settingsB.Temperature, afterSecond.Parameters[C.Temperature].Value);
        Assert.Equal(settingsA.Exposure, afterFirst.Parameters[C.Exposure].Value);
        Assert.Equal(settingsA.Tint, afterFirst.Parameters[C.Tint].Value);
        foreach (string key in new[] { C.Temperature, C.Tint, C.Exposure })
        {
            Assert.Empty(afterFirst.Parameters[key].Keyframes);
        }

        Assert.Single(afterFirst.Parameters[C.Saturation].Keyframes);
        if (levels)
        {
            Assert.Equal(settingsA.Contrast, afterFirst.Parameters[C.Contrast].Value);
            Assert.Empty(afterFirst.Parameters[C.Contrast].Keyframes);
        }
        else
        {
            Assert.Equal(0.1, afterFirst.Parameters[C.Contrast].Value);
            Assert.Equal(0.4, Assert.Single(afterFirst.Parameters[C.Contrast].Keyframes).Value);
        }

        Assert.True(undo.Undo());
        Assert.Equal(before, ProjectSerializer.Serialize(project));
    }
}
