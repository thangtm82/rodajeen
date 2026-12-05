using Rodaje.App.Localization;
using Rodaje.App.Services.Titles;
using Rodaje.App.Views.Analysis;
using Rodaje.App.Views.Transcript;
using Rodaje.App.Views.Subtitles;
using Rodaje.Core.Commands;
using Rodaje.Core.Editing;
using Rodaje.Core.Model;
using Rodaje.Core.Serialization;
using Rodaje.Core.Timing;

namespace Rodaje.App.Tests.Transcription;

public sealed class TranscriptPanelLocalizationTests
{
    private static Time S(double seconds) => Time.FromSeconds(seconds);

    [Theory]
    [InlineData("en", "es", "eh", "bueno", "Words: 4 · Selected: 1 · Search matches: 2", "0.4", "1.5", "review", "0.6 s · 0.9 s pause", "Speaker 2")]
    [InlineData("es", "en", "um", "well", "Palabras: 4 · Seleccionadas: 1 · Resultados: 2", "0,4", "1,5", "revisar", "0,6 s · pausa de 0,9 s", "Hablante 2")]
    public void PanelLocaleChangesCaptionsButNotSpeechDataOrReviewedChoices(
        string uiLanguage, string speechLanguage, string safe, string doubtful, string summary,
        string safeTime, string doubtfulTime, string review, string pause, string speakerSuggestion)
    {
        Project project = Talk(speechLanguage, safe, doubtful);
        Sequence sequence = project.Sequences[0];
        var model = new TranscriptPanelModel();
        Assert.True(model.Rebuild(project, sequence));
        string originalJson = ProjectSerializer.Serialize(project);
        var ui = new TranscriptPanelText(new UiText(uiLanguage));

        model.Find("Tấm");
        Assert.True(model.FindNext());
        Assert.Equal(0, model.SelectionFirst);
        Assert.Equal(summary, ui.Summary(model));
        Assert.Equal("Tấm", model.Document.Words[0].Text);
        Assert.Equal("Nhân chứng {1}", Assert.Single(model.Speakers).Name);
        Assert.Equal(speakerSuggestion, ui.SpeakerName(2));
        Assert.True(model.FindNext());
        Assert.Equal(3, model.SelectionFirst);

        Assert.Collection(model.Fillers,
            checkedChoice =>
            {
                Assert.True(checkedChoice.IsChecked);
                Assert.Equal(safe + " · " + safeTime + " s", ui.Filler(model.Document, checkedChoice));
            },
            reviewedChoice =>
            {
                Assert.False(reviewedChoice.IsChecked);
                Assert.Equal(doubtful + " · " + doubtfulTime + " s · " + review, ui.Filler(model.Document, reviewedChoice));
            });
        PauseChoice pauseChoice = Assert.Single(model.Pauses);
        Assert.Equal(S(0.6), pauseChoice.Start);
        Assert.Equal(S(1.5), pauseChoice.End);
        Assert.Equal(pause, ui.Pause(pauseChoice));
        Assert.Equal(originalJson, ProjectSerializer.Serialize(project));

        // Applying the checked filler leaves the unchecked review word; undo restores the original document and project.
        var remove = Assert.IsAssignableFrom<ICommand>(model.RemoveFillers());
        remove.Apply(project);
        Assert.True(model.Rebuild(project, sequence, version: 1));
        Assert.Equal(["Tấm", doubtful, "Tấm"], model.Document.Words.Select(w => w.Text));
        Assert.Equal(speechLanguage, project.Transcripts[0].Language);
        remove.Revert(project);
        Assert.Equal(originalJson, ProjectSerializer.Serialize(project));
    }

    [Theory]
    [InlineData("en", "Select a clip with speech.", "using “Auto subtitles”", "The track “Giọng đọc {1}” is locked.")]
    [InlineData("es", "Selecciona un clip con voz.", "«Subtítulos automáticos»", "La pista «Giọng đọc {1}» está bloqueada:")]
    public void QuickToolLocalizesReasonsWithoutChangingItsRequirements(
        string language, string chooseClip, string empty, string locked)
    {
        Project project = Talk("es", "eh", "bueno");
        Sequence sequence = project.Sequences[0];
        var ui = new TranscriptPanelText(new UiText(language));
        QuickToolState State(params string[] selection) =>
            QuickTools.State(QuickTools.RemoveFillers, project, sequence, selection, noiseModule: false);

        Assert.Equal(chooseClip, ui.QuickReason(State()));
        Assert.True(State("c").Available);
        Assert.Null(ui.QuickReason(State("c")));
        sequence.AudioTracks[0].Locked = true;
        QuickToolState lockedState = State("c");
        Assert.False(lockedState.Available);
        Assert.StartsWith(locked, ui.QuickReason(lockedState));
        Assert.Contains("«Giọng đọc {1}»", lockedState.Reason);
        project.Transcripts.Clear();
        QuickToolState noTranscript = State("c");
        Assert.False(noTranscript.Available);
        Assert.Contains(empty, ui.QuickReason(noTranscript));
        Assert.Equal(ui.Empty, ui.QuickReason(noTranscript));
        Assert.Equal("External error {0}", ui.QuickReason(new QuickToolState(false, "External error {0}")));
    }

    [Theory]
    [InlineData("en", "saved transcript", "Text Inspector")]
    [InlineData("es", "transcripción guardada", "Inspector de texto")]
    public void SourceWordCorrectionAndTimelineCaptionCorrectionAreIndependent(
        string language, string savedTranscript, string inspector)
    {
        Project project = Talk("en", "um", "well");
        MediaTranscript saved = project.Transcripts[0];
        saved.Words[0].Text = "Domition";
        Sequence sequence = project.Sequences[0];
        var ui = new TranscriptPanelText(new UiText(language));
        Assert.Contains(savedTranscript, ui.Get("CorrectScope"));
        Assert.Contains(inspector, ui.Get("CorrectScope"));

        var source = sequence.GetClip("c").Clip;
        var segments = AutoSubtitles.ToSequence(source, saved);
        AutoSubtitles.Command("s", segments, SubtitleStyles.NewSubtitle()).Apply(project);
        var captions = sequence.VideoTracks.Single(t => t.Role == TrackRoles.Subtitles);
        Clip firstCaption = captions.Clips[0];
        string captionId = firstCaption.Id;
        GeneratorWord oldWord = firstCaption.Generator!.Words![0];
        var interval = (oldWord.Start, oldWord.End);
        string initial = ProjectSerializer.Serialize(project);

        var model = new TranscriptPanelModel();
        Assert.True(model.Rebuild(project, sequence));
        model.SelectWord(0);
        ICommand transcriptEdit = Assert.IsAssignableFrom<ICommand>(model.CorrectWord("Domitian"));
        transcriptEdit.Apply(project);
        Assert.Equal("Domitian", project.Transcripts[0].Words[0].Text);
        Assert.Equal("Domition", sequence.GetClip(captionId).Clip.Generator!.Words![0].Text);
        Assert.Contains("Domition", sequence.GetClip(captionId).Clip.Generator!.Text);
        string afterTranscript = ProjectSerializer.Serialize(project);

        SequenceEditCommand captionEdit = Edits.CorrectSubtitleWord("s", captionId, 0, "Domitian");
        captionEdit.Apply(project);
        ClipGenerator caption = sequence.GetClip(captionId).Clip.Generator!;
        GeneratorWord corrected = caption.Words![0];
        Assert.Equal("Domitian", corrected.Text);
        Assert.Contains("Domitian", caption.Text);
        Assert.Equal(interval, (corrected.Start, corrected.End));
        Assert.Single(sequence.VideoTracks, t => t.Role == TrackRoles.Subtitles);
        captionEdit.Revert(project);
        Assert.Equal(afterTranscript, ProjectSerializer.Serialize(project));
        transcriptEdit.Revert(project);
        Assert.Equal(initial, ProjectSerializer.Serialize(project));
    }

    private static Project Talk(string speechLanguage, string safe, string doubtful)
    {
        return new Project
        {
            Id = "p", Name = "Tấm bia bạc",
            Media = [new MediaRef { Id = "m", Path = "Tấm bia bạc.wav", Duration = S(4), HasAudio = true, SampleRate = 48000, AudioChannels = 2 }],
            Sequences = [new Sequence
            {
                Id = "s", Name = "Đoạn mở đầu", FrameRate = Rational.Fps30,
                AudioTracks = [new Track { Id = "a", Name = "Giọng đọc {1}", Kind = TrackKind.Audio,
                    Clips = [new Clip { Id = "c", MediaId = "m", SourceOut = S(4) }] }],
            }],
            Transcripts = [new MediaTranscript
            {
                Id = "t", MediaId = "m", Model = "offline", Language = speechLanguage, MediaDuration = S(4),
                Speakers = [new TranscriptSpeaker { Id = "speaker", Name = "Nhân chứng {1}", Color = "#123456" }],
                Words =
                [
                    Word("Tấm", 0, 0.25),
                    Word(safe, 0.4, 0.6),
                    Word(doubtful, 1.5, 1.65),
                    Word("Tấm", 1.75, 2),
                ],
            }],
        };

        static SpokenWord Word(string text, double start, double end) => new()
        {
            Text = text, Start = S(start), End = S(end), Confidence = 1, SpeakerId = "speaker",
        };
    }
}
