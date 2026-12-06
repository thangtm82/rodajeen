using Rodaje.Analysis.Video;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Views.Analysis;
using Rodaje.Core.Commands;
using Rodaje.Core.Model;
using Rodaje.Core.Serialization;
using Rodaje.Core.Timing;
using S = Rodaje.Core.Model.BuiltInEffects;

namespace Rodaje.App.Tests.Analysis;

public sealed class StabilizeLocalizationTests
{
    [Theory]
    [InlineData("en", '.', "first clip analyzed successfully", "2 clips stabilized.", "Undo", "Stabilize")]
    [InlineData("es", ',', "primer clip analizado correctamente", "2 clips estabilizados.", "Deshacer", "Estabilizar")]
    public void PreviewUsesFirstSuccessfulAnalysisAndUndoRestoresTheWholeBatch(
        string locale, char decimalSeparator, string firstHelp, string done, string undoLabel, string history)
    {
        static Clip FixtureClip(string id, double start, double sourceIn) => new()
        {
            Id = id, MediaId = "shared", Start = Time.FromSeconds(start), SourceIn = Time.FromSeconds(sourceIn),
            SourceOut = Time.FromSeconds(sourceIn + 2),
        };
        Clip failed = FixtureClip("failed", 0, 0);
        Clip first = FixtureClip("first", 2, 1);
        Clip second = FixtureClip("second", 4, 4);
        first.Effects.Add(new EffectInstance { Id = "transform", Type = S.Transform });
        second.Effects.Add(new EffectInstance { Id = "disabled", Type = S.Stabilize, Enabled = false });
        second.Effects.Add(new EffectInstance { Id = "active", Type = S.Stabilize, Enabled = true });
        var sequence = new Sequence
        {
            Id = "s", VideoTracks = [new Track { Id = "v", Kind = TrackKind.Video, Clips = [failed, first, second] }],
        };
        var project = new Project
        {
            Id = "p", Sequences = [sequence],
            Media = [new MediaRef { Id = "shared", Name = "Tấm bia bạc {0}", Duration = Time.FromSeconds(12), HasVideo = true, FrameRate = Rational.Fps30 }],
        };
        MotionTrack a = Track(1080, 30, 0.007);
        MotionTrack b = Track(720, 120, 0.04);
        string firstKey = StabilizationStore.KeyFor("same-source", a.FirstFrame, a.Motions.Count);
        string secondKey = StabilizationStore.KeyFor("same-source", b.FirstFrame, b.Motions.Count);
        Assert.NotEqual(firstKey, secondKey);

        (string ClipId, string Key, MotionTrack Track)[] analyses = [(first.Id, firstKey, a), (second.Id, secondKey, b)];
        var ui = new UiText(locale);
        var text = new StabilizeText(ui);
        string preview = text.Preview(analyses, 0.65, true);
        Assert.StartsWith(text.Preview([analyses[0]], 0.65, true), preview, StringComparison.Ordinal);
        Assert.NotEqual(text.Preview([analyses[0]], 0.65, true), text.Preview([analyses[1]], 0.65, true));
        Assert.NotEqual(preview, text.Preview(analyses, 0.65, false));
        Assert.Contains(decimalSeparator, preview[..preview.IndexOf(" → ", StringComparison.Ordinal)]);
        Assert.Contains(firstHelp, preview, StringComparison.Ordinal);
        Assert.Equal("65 %", text.Intensity(0.65));
        string raw = text.Format("UnsupportedFormat", "yuv {0} Tấm bia bạc");
        Assert.Contains("yuv {0} Tấm bia bạc", raw, StringComparison.Ordinal);
        Assert.Contains(done, text.Summary(2, [raw, raw]), StringComparison.Ordinal);
        Assert.Contains("(2 clips)", text.Summary(2, [raw, raw]), StringComparison.Ordinal);
        Assert.Equal(undoLabel, text.Get("Undo"));

        string before = ProjectSerializer.Serialize(project);
        var undo = new UndoStack(project);
        var (step, count) = VideoAnalysisEdits.StabilizeBatch(sequence, analyses, 0.65, autoCrop: true);
        CompositeCommand batch = Assert.IsType<CompositeCommand>(step);
        Assert.Equal(2, count);
        Assert.Equal("Estabilizar", batch.Description);
        Assert.Equal(history, HistoryText.CommandCaption(batch).Display(ui, batch.Description));
        Assert.Equal(history, HistoryText.CommandCaption(batch.Commands[0]).Display(ui, batch.Commands[0].Description));
        undo.Execute(batch);

        Assert.Empty(sequence.GetClip(failed.Id).Clip.Effects);
        Clip afterFirst = sequence.GetClip(first.Id).Clip;
        Clip afterSecond = sequence.GetClip(second.Id).Clip;
        Assert.Equal((Time.FromSeconds(2), Time.FromSeconds(1)), (afterFirst.Start, afterFirst.SourceIn));
        Assert.Equal((Time.FromSeconds(4), Time.FromSeconds(4)), (afterSecond.Start, afterSecond.SourceIn));
        Assert.Equal([S.Stabilize, S.Transform], afterFirst.Effects.Select(effect => effect.Type));
        Assert.False(afterSecond.Effects[0].Enabled);
        Assert.Equal("active", afterSecond.Effects[1].Id);
        AssertEffect(afterFirst.Effects[0], firstKey);
        AssertEffect(afterSecond.Effects[1], secondKey);
        Assert.True(undo.Undo());
        Assert.Equal(before, ProjectSerializer.Serialize(project));
    }

    private static MotionTrack Track(int height, int firstFrame, double amplitude)
    {
        FrameMotion[] motions = [FrameMotion.None, .. Enumerable.Range(1, 39).Select(i =>
            new FrameMotion(Similarity.FromParts(0, 1, i % 2 == 0 ? amplitude : -amplitude, amplitude * Math.Sin(i)), 80, i % 3 == 0 ? 0 : 60))];
        return new MotionTrack(1920, height, Rational.Fps30, firstFrame, motions);
    }

    private static void AssertEffect(EffectInstance effect, string key)
    {
        Assert.True(effect.Enabled);
        Assert.Equal(0.65, effect.Parameters[S.StabilizeParameters.Intensity].Value);
        Assert.Equal("auto", effect.Options[S.StabilizeOptions.Crop]);
        Assert.Equal(key, effect.Options[S.StabilizeOptions.Analysis]);
    }
}
