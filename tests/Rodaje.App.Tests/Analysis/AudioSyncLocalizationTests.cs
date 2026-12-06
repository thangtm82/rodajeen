using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Views.Analysis;
using Rodaje.Core.Commands;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;

namespace Rodaje.App.Tests.Analysis;

public sealed class AudioSyncLocalizationTests
{
    [Theory]
    [InlineData("en", "Reference: “Máy quay”. “Giọng đọc” −90 frames. No matching audio: Tiếng nền.", "“Giọng đọc” +1 frame", "Sync by audio")]
    [InlineData("es", "Referencia: «Máy quay». «Giọng đọc» −90 fotogramas. Sin sonido común: Tiếng nền.", "«Giọng đọc» +1 fotograma", "Sincronizar por el sonido")]
    public void SourceInAndReferenceOrderStayStableInLocalizedSyncResults(string locale, string expected, string oneFrame, string history)
    {
        static Time S(double seconds) => Time.FromSeconds(seconds);
        var reference = new Clip { Id = "ref", MediaId = "camera", Start = Time.Zero, SourceIn = S(1), SourceOut = S(5) };
        var second = new Clip { Id = "second", MediaId = "voice", Start = S(4), SourceIn = Time.Zero, SourceOut = S(4) };
        var sequence = new Sequence
        {
            Id = "seq",
            FrameRate = Rational.Fps30,
            AudioTracks =
            [
                new Track { Id = "a1", Kind = TrackKind.Audio, Clips = [reference] },
                new Track { Id = "a2", Kind = TrackKind.Audio, Clips = [second] },
            ],
        };
        var project = new Project
        {
            Id = "p",
            Media =
            [
                new MediaRef { Id = "camera", Name = "Máy quay", Duration = S(12), HasAudio = true },
                new MediaRef { Id = "voice", Name = "Giọng đọc", Duration = S(8), HasAudio = true },
            ],
            Sequences = [sequence],
        };
        Assert.Equal(["ref", "second"], QuickTools.SyncCandidates(sequence, ["second", "ref"], _ => true));
        Assert.Equal(["ref", "second"], QuickTools.SyncCandidates(sequence, ["ref", "second"], _ => true));

        var undo = new UndoStack(project);
        Time original = second.Start;
        SequenceEditCommand command = Edits.AlignByAudio(sequence.Id, "ref", [("second", S(2))]);
        undo.Execute(command);
        Assert.Equal(S(1), sequence.GetClip("second").Clip.Start);
        Assert.Equal(Time.Zero, sequence.GetClip("ref").Clip.Start);
        Assert.Equal(S(1), sequence.GetClip("ref").Clip.SourceIn);
        var ui = new UiText(locale);
        var text = new AudioSyncText(ui);
        string shift = text.Shift("Giọng đọc", sequence.GetClip("second").Clip.Start - original, sequence.FrameRate);
        Assert.Equal(expected, text.Result("Máy quay", [shift], ["Tiếng nền"]));
        Assert.Equal(oneFrame, text.Shift("Giọng đọc", Time.FromFrames(1, Rational.Fps30), Rational.Fps30));
        Assert.Equal("Sincronizar por el sonido", command.Description);
        Assert.Equal(history, HistoryText.CommandCaption(command).Display(ui, command.Description));

        Assert.True(undo.Undo());
        Assert.Equal(original, sequence.GetClip("second").Clip.Start);
        Assert.Equal(Time.Zero, sequence.GetClip("ref").Clip.Start);
    }
}
