using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Views.Analysis;
using Rodaje.Core.Commands;
using Rodaje.Core.Model;
using Rodaje.Core.Serialization;
using Rodaje.Core.Timing;

namespace Rodaje.App.Tests.Analysis;

public sealed class NoiseReductionLocalizationTests
{
    [Theory]
    [InlineData("en", "A/B plays the first cleaned clip only", "up to 12 dB", "Reduce noise")]
    [InlineData("es", "A/B reproduce solo el primer clip limpio", "hasta 12 dB", "Reducir ruido")]
    public void CleanAudioKeepsTheCueAlignedAndPreservesStoredNamesThroughUndo(string locale, string help, string intensity, string history)
    {
        static Time S(double seconds) => Time.FromSeconds(seconds);
        var audio = new Clip
        {
            Id = "audio", MediaId = "source", Start = S(10), SourceIn = S(4), SourceOut = S(8), LinkId = "linked",
            Effects = [new EffectInstance
            {
                Id = "gain", Type = BuiltInEffects.Audio,
                Parameters = { [BuiltInEffects.AudioParameters.GainDb] = new Parameter { Keyframes = [new Keyframe(S(5.2), -3)] } },
            }],
        };
        var video = new Clip { Id = "video", MediaId = "source", Start = S(10), SourceIn = S(4), SourceOut = S(8), LinkId = "linked" };
        var sequence = new Sequence
        {
            Id = "seq",
            AudioTracks = [new Track { Id = "a", Kind = TrackKind.Audio, Clips = [audio] }],
            VideoTracks = [new Track { Id = "v", Kind = TrackKind.Video, Clips = [video] }],
            Markers = [new Marker { Id = "cue", Name = "Tấm bia bạc", Time = S(11.2) }],
        };
        var project = new Project
        {
            Id = "p", Sequences = [sequence],
            Media = [new MediaRef { Id = "source", Name = "Giọng đọc", Duration = S(12), HasAudio = true, HasVideo = true, FrameRate = Rational.Fps30 }],
        };
        Assert.Same(audio, NoiseReduction.TargetClip(sequence, ["video"], _ => true));
        Assert.Equal((S(2), S(10)), NoiseReduction.Window(audio, S(12)));
        var cleaned = new CleanAudio("sach.wav", "nguon.mp4", S(2), S(8), 8 * NoiseReduction.SampleRate);
        var media = NoiseReduction.Media("clean", cleaned, "Giọng đọc (sin ruido)");
        string before = ProjectSerializer.Serialize(project);
        var undo = new UndoStack(project);
        ICommand item = NoiseReduction.Command(sequence.Id, audio.Id, media, cleaned.Offset);
        undo.Execute(item);

        Clip result = sequence.GetClip(audio.Id).Clip;
        Keyframe cue = Assert.Single(result.Effects[0].Parameters[BuiltInEffects.AudioParameters.GainDb].Keyframes);
        Assert.Equal((S(2), S(6), S(10)), (result.SourceIn, result.SourceOut, result.Start));
        Assert.Equal(S(3.2), cue.Time);
        Assert.Equal(S(11.2), result.TimeMap.TimelineOf(cue.Time));
        Assert.Equal(S(11.2), sequence.GetClip(video.Id).Clip.TimeMap.TimelineOf(S(5.2)));
        Assert.Equal(S(11.2), Assert.Single(sequence.Markers).Time);
        Assert.Equal("Giọng đọc (sin ruido)", project.FindMedia("clean")?.Name);

        var ui = new UiText(locale);
        var text = new NoiseReductionText(ui);
        Assert.Contains(help, text.Ready(2), StringComparison.Ordinal);
        Assert.Equal(intensity, text.Intensity(12));
        Assert.Contains("Tấm bia bạc {0}.wav", text.Format("CleanFailed", "Tấm bia bạc {0}.wav"), StringComparison.Ordinal);
        Assert.Equal("Reducir ruido", item.Description);
        Assert.Equal(history, HistoryText.CommandCaption(item).Display(ui, item.Description));
        CompositeCommand batch = Assert.IsType<CompositeCommand>(NoiseReduction.BatchCommand([item, item]));
        Assert.Equal(history, HistoryText.CommandCaption(batch).Display(ui, batch.Description));

        Assert.True(undo.Undo());
        Assert.Equal(before, ProjectSerializer.Serialize(project));
    }
}
