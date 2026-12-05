using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Inspector;
using Rodaje.App.Views.Subtitles;
using Rodaje.App.Views.Transcript;
using Rodaje.Core.Commands;
using Rodaje.Core.Model;
using Rodaje.Core.Serialization;
using Rodaje.Core.Timing;

namespace Rodaje.App.Tests.Subtitles;

public sealed class SubtitleWordLocalizationTests
{
    private static Time S(double value) => Time.FromSeconds(value);

    [Theory]
    [InlineData("en", "0:08.6", "Move playhead", "Word 2", "3 words", "Correct subtitle word", "Split subtitle", "Join subtitles")]
    [InlineData("es", "0:08,6", "Llevar el cursor", "Palabra 2", "3 palabras", "Corregir palabra del subtítulo", "Dividir subtítulo", "Unir subtítulos")]
    public void TimelineWordsUseLocalePresentationButKeepTimingAcrossCorrectSplitJoinAndUndo(
        string locale, string stamp, string seek, string name, string count, string correctedCaption, string splitCaption, string joinCaption)
    {
        var ui = new UiText(locale);
        Project project = ProjectWithWords();
        var stack = new UndoStack(project);
        Clip GetCaption() => project.Sequences[0].GetClip("caption").Clip;
        var word = GetCaption().Generator!.Words![1];
        Assert.Equal(S(8.6), TitleEditor.WordTime(GetCaption(), word));
        Assert.Equal(stamp, SubtitleWordText.TimeLabel(ui, GetCaption(), word));
        Assert.Equal("0:08,6", AutoSubtitles.Clock(TitleEditor.WordTime(GetCaption(), word)));
        Assert.StartsWith(seek, SubtitleWordText.SeekName(ui, stamp), StringComparison.Ordinal);
        Assert.Equal(name, SubtitleWordText.WordName(ui, 1));
        Assert.Equal(count, SubtitleWordText.Summary(ui, 3));
        Assert.Contains(word.Text, SubtitleWordText.SplitName(ui, word.Text), StringComparison.Ordinal);

        string initial = ProjectSerializer.Serialize(project);
        SequenceEditCommand correct = Edits.CorrectSubtitleWord("s", "caption", 1, "bia");
        VerifyHistory(ui, correct, "Corregir palabra", correctedCaption);
        stack.Execute(correct);
        Assert.Equal("Tấm bia bạc", GetCaption().Generator!.Text);
        Assert.Equal((word.Start, word.End), (GetCaption().Generator!.Words![1].Start, GetCaption().Generator!.Words![1].End));
        Assert.Equal((S(8.2), S(9.4)), (GetCaption().Start, GetCaption().End));
        Assert.Equal("#FFD400", GetCaption().Generator!.Style!.Highlight!.Color);
        string afterCorrection = ProjectSerializer.Serialize(project);

        SequenceEditCommand split = Edits.SplitSubtitleAtWord("s", "caption", 1);
        VerifyHistory(ui, split, "Dividir subtítulo", splitCaption);
        stack.Execute(split);
        string rightId = Assert.Single(split.CreatedIds);
        Assert.Equal(S(8.6), GetCaption().End);
        Clip right = project.Sequences[0].GetClip(rightId).Clip;
        Assert.Equal("bia bạc", right.Generator!.Text);
        Assert.Equal(S(8.6), TitleEditor.WordTime(right, right.Generator.Words![0]));
        string afterSplit = ProjectSerializer.Serialize(project);

        SequenceEditCommand join = Edits.JoinSubtitleWithNext("s", "caption");
        VerifyHistory(ui, join, "Unir subtítulos", joinCaption);
        stack.Execute(join);
        Assert.Equal("Tấm bia bạc", GetCaption().Generator!.Text);
        Assert.Equal(S(8.6), TitleEditor.WordTime(GetCaption(), GetCaption().Generator!.Words![1]));
        Assert.Equal(S(9.4), GetCaption().End);

        Assert.True(stack.Undo());
        Assert.Equal(afterSplit, ProjectSerializer.Serialize(project));
        Assert.True(stack.Undo());
        Assert.Equal(afterCorrection, ProjectSerializer.Serialize(project));
        Assert.True(stack.Undo());
        Assert.Equal(initial, ProjectSerializer.Serialize(project));
    }

    [Theory]
    [InlineData("en", "Correct transcript word", "Split transcript paragraph", "Remove pauses", "Remove filler words")]
    [InlineData("es", "Corregir palabra de la transcripción", "Partir párrafo de la transcripción", "Quitar pausas", "Quitar muletillas")]
    public void TranscriptHistoryCaptionsDoNotChangeDescriptionsOrSourceData(
        string locale, string correction, string paragraph, string pauses, string fillers)
    {
        var ui = new UiText(locale);
        Project project = ProjectWithWords();
        Sequence sequence = project.GetSequence("s");
        var model = new TranscriptPanelModel();
        Assert.True(model.Rebuild(project, sequence));
        model.SelectWord(0);
        ICommand correct = Assert.IsAssignableFrom<ICommand>(model.CorrectWord("Domitian"));
        VerifyHistory(ui, correct, "Corregir palabra", correction);
        VerifyHistory(ui, Assert.IsAssignableFrom<ICommand>(model.SplitParagraph()), "Partir párrafo", paragraph);
        VerifyHistory(ui, Edits.RemovePauses("s", "audio", S(0.6), S(0.15), true), "Quitar pausas", pauses);
        VerifyHistory(ui, Edits.RemovePauses("s", [("audioClip", S(0.2), S(0.8))], S(0.15), true), "Quitar pausas", pauses);
        VerifyHistory(ui, Edits.RemoveFillers("s", "audio", [1], true), "Quitar muletillas", fillers);

        string initial = ProjectSerializer.Serialize(project);
        correct.Apply(project);
        Assert.Equal("Domitian", project.Transcripts[0].Words[0].Text);
        Assert.Equal("Tấm bíà{0} bạc", sequence.GetClip("caption").Clip.Generator!.Text);
        correct.Revert(project);
        Assert.Equal(initial, ProjectSerializer.Serialize(project));

        var untagged = new EditTranscriptCommand("m", t => t, "custom caption {1}");
        Assert.Equal(untagged.Description, HistoryText.CommandCaption(untagged).Display(ui, untagged.Description));
    }

    private static void VerifyHistory(UiText text, ICommand command, string description, string caption)
    {
        Assert.Equal(description, command.Description);
        HistoryCaption history = HistoryText.CommandCaption(command);
        Assert.NotNull(history.Key);
        Assert.Equal(caption, history.Display(text, command.Description));
    }

    private static Project ProjectWithWords() => new()
    {
        Id = "p", Name = "Tấm bia bạc",
        Media = [new MediaRef { Id = "m", Path = "Tấm bia bạc.wav", Duration = S(5), HasAudio = true, SampleRate = 48000, AudioChannels = 2 }],
        Sequences = [new Sequence
        {
            Id = "s", Name = "Đoạn mở đầu", FrameRate = Rational.Fps25,
            AudioTracks = [new Track { Id = "audio", Name = "Voz", Kind = TrackKind.Audio,
                Clips = [new Clip { Id = "audioClip", MediaId = "m", SourceOut = S(5) }] }],
            VideoTracks = [new Track { Id = "captions", Name = "Phụ đề", Kind = TrackKind.Video, Role = TrackRoles.Subtitles,
                Clips = [new Clip
                {
                    Id = "caption", Start = S(8.2), SourceIn = S(1), SourceOut = S(2.2),
                    Generator = new ClipGenerator
                    {
                        Text = "Tấm bíà{0} bạc",
                        Style = new TextStyle { Highlight = new StyleHighlight { Color = "#FFD400" } },
                        Words =
                        [
                            new GeneratorWord { Start = S(1), End = S(1.4), Text = "Tấm" },
                            new GeneratorWord { Start = S(1.4), End = S(1.8), Text = "bíà{0}" },
                            new GeneratorWord { Start = S(1.8), End = S(2.2), Text = "bạc" },
                        ],
                    },
                }] }],
        }],
        Transcripts = [new MediaTranscript
        {
            Id = "transcript", MediaId = "m", Language = "en", Model = "offline", MediaDuration = S(5),
            Words = [new SpokenWord { Text = "Domition", Start = S(0), End = S(0.2), Confidence = 1 }],
        }],
    };
}
