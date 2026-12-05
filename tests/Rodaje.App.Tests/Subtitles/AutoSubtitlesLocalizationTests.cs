using System.Text.Json;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Modules;
using Rodaje.App.Services.Transcripts;
using Rodaje.App.Services.Titles;
using Rodaje.App.Views.Analysis;
using Rodaje.App.Views.Subtitles;
using Rodaje.Core.Commands;
using Rodaje.Core.Editing;
using Rodaje.Core.Model;
using Rodaje.Core.Serialization;
using Rodaje.Core.Timing;
using Rodaje.Media.Ai;
using Rodaje.Modules.Protocol;

namespace Rodaje.App.Tests.Subtitles;

public sealed class AutoSubtitlesLocalizationTests
{
    private static Time S(double seconds) => Time.FromSeconds(seconds);

    [Theory]
    [InlineData("en", "Language requested for this draft: English.", "with: Spanish.", "Used the saved transcript.", "0:01.3–1:15.0")]
    [InlineData("es", "Idioma solicitado para este borrador: Inglés.", "con: Español.", "Se usó la transcripción guardada.", "0:01,3–1:15,0")]
    public void ChangingTheRequestedLanguageDoesNotReplaceTheReviewedDraft(
        string language, string draftRequest, string nextRequest, string saved, string clock)
    {
        var text = new UiText(language);
        var ui = new AutoSubtitlesText(text);
        var draft = new TranscriptionDraft();
        Project project = MakeProject();
        string before = ProjectSerializer.Serialize(project);
        Sequence sequence = project.Sequences[0];
        Clip clip = sequence.VideoTracks[0].Clips[0];

        draft.Begin();
        IReadOnlyList<SpeechSegment> previous = AutoSubtitles.ToSequence(clip, Result("en", "Made of stone"));
        draft.Complete("en", previous, AutoSubtitles.Cues(previous, sequence.FrameRate));
        string review = ui.Result(draft, "es", 1, fromStored: true, detected: "en");
        Assert.Contains(draftRequest, review, StringComparison.Ordinal);
        Assert.Contains(nextRequest, review, StringComparison.Ordinal);
        Assert.Contains(saved, review, StringComparison.Ordinal);
        Assert.Same(previous, draft.Segments);
        Assert.True(draft.CanApply);
        Assert.True(draft.CanTranscribe("es"));
        Assert.Equal("Made of stone", Assert.Single(draft.Cues).Text);

        // Applying first still applies the visible draft, not the newly selected request language.
        var command = AutoSubtitles.Command(sequence.Id, draft.Segments!, SubtitleStyles.NewSubtitle());
        command.Apply(project);
        Track captions = project.GetSequence(sequence.Id).VideoTracks[^1];
        Assert.Equal("Made of stone", Assert.Single(captions.Clips).Generator!.Text);
        Assert.Equal(ui.Get("Title"), HistoryText.CommandCaption(command).Display(text, command.Description));
        Assert.Equal(AutoSubtitles.Description, command.Description);
        command.Revert(project);
        Assert.Equal(before, ProjectSerializer.Serialize(project));

        // An explicit second pass replaces, rather than relabels, the previously reviewed cues.
        draft.Begin();
        Assert.False(draft.CanApply);
        Assert.Empty(draft.Cues);
        IReadOnlyList<SpeechSegment> replacement = AutoSubtitles.ToSequence(clip, Result("es", "Hecho de plata"));
        draft.Complete("es", replacement, AutoSubtitles.Cues(replacement, sequence.FrameRate));
        string updated = ui.Result(draft, "es", 1, fromStored: false, detected: "es");
        Assert.DoesNotContain(saved, updated, StringComparison.Ordinal);
        Assert.DoesNotContain(nextRequest, updated, StringComparison.Ordinal);
        Assert.Equal("Hecho de plata", Assert.Single(draft.Cues).Text);
        Assert.Equal(clock, AutoSubtitles.Range(S(1.25), S(75), text.NumberFormat));
        Assert.Equal("0:01,3–1:15,0", AutoSubtitles.Range(S(1.25), S(75)));
    }

    [Theory]
    [InlineData("en", "First detected language:", "Select a clip with speech")]
    [InlineData("es", "Primer idioma detectado:", "Selecciona un clip con voz")]
    public void LanguageOptionsArePresentationOnlyAndSavedTranscriptStaysWithMediaId(
        string language, string detectedLabel, string clipHint)
    {
        Project project = MakeProject();
        MediaRef original = project.Media[0];
        MediaTranscript stored = MediaTranscriber.FromTranscript(Result("en", "Made of stone"), original,
            "saved", "auto", "base", DateTime.UnixEpoch);
        project.Transcripts.Add(stored);
        var ui = new AutoSubtitlesText(new UiText(language));
        Assert.Equal(["auto", "es", "en", "pt"], AutoSubtitles.Languages.Select(option => option.Id));
        using JsonDocument parameters = AutoSubtitles.Parameters("pt");
        Assert.Equal("pt", parameters.RootElement.GetProperty("language").GetString());

        // Ordinary relink retains the original ID and transcript, including for a same-length alternate take.
        MediaRelinkEdits.Relink(project, [new MediaRelinkTarget(original.Id, "moved/Tấm bia đá.mp4")]);
        Assert.Same(stored, MediaTranscriber.Reusable(project, original.Id, "auto"));
        MediaRelinkEdits.Relink(project, [new MediaRelinkTarget(original.Id, "different/Tấm bia bạc.mp4")]);
        Assert.Same(stored, MediaTranscriber.Reusable(project, original.Id, "en"));
        Assert.Null(MediaTranscriber.Reusable(project, original.Id, "es"));
        Assert.Null(MediaTranscriber.Reusable(project, "replacement", "auto"));
        Assert.Equal("Made of stone", string.Join(' ', stored.Words.Select(w => w.Text)));

        var draft = new TranscriptionDraft();
        IReadOnlyList<SpeechSegment> segments = AutoSubtitles.ToSequence(project.Sequences[0].VideoTracks[0].Clips[0], stored);
        draft.Complete("auto", segments, AutoSubtitles.Cues(segments, project.Sequences[0].FrameRate));
        Assert.Contains(detectedLabel, ui.Result(draft, "auto", 1, true, "en"), StringComparison.Ordinal);
        Assert.DoesNotContain(detectedLabel, ui.Result(draft, "auto", 1, true, "auto"), StringComparison.Ordinal);

        // Import-and-replace gives the alternate take its own media ID and no inherited transcript.
        MediaRef alternate = original.Clone();
        alternate.Id = "replacement";
        alternate.Path = "new-import/Tấm bia bạc.mp4";
        project.Media.Add(alternate);
        Edits.ReplaceMedia("s", "clip", alternate.Id).Apply(project);
        Assert.Equal(alternate.Id, project.GetSequence("s").GetClip("clip").Clip.MediaId);
        Assert.Null(MediaTranscriber.Reusable(project, alternate.Id, "auto"));
        var refreshed = MediaTranscriber.FromTranscript(Result("en", "Made of silver"), alternate,
            "refreshed", "en", "base", DateTime.UnixEpoch);
        IReadOnlyList<SpeechSegment> refreshedSegments = AutoSubtitles.ToSequence(project.GetSequence("s").GetClip("clip").Clip, refreshed);
        var combined = new ModuleProposal(AutoSubtitles.Description, "s", [],
            _ => [new SetTranscriptCommand(alternate.Id, refreshed), AutoSubtitles.Command("s", refreshedSegments, SubtitleStyles.NewSubtitle())])
            { HistoryLabelId = "AutoSubtitles" };
        ICommand batch = combined.CreateCommand(project);
        Assert.Equal(ui.Get("Title"), HistoryText.CommandCaption(batch).Display(new UiText(language), batch.Description));
        batch.Apply(project);
        Assert.Equal("Made of silver", string.Join(' ', project.FindTranscript(alternate.Id)!.Words.Select(w => w.Text)));
        Assert.Equal("Made of silver", Assert.Single(project.GetSequence("s").VideoTracks[^1].Clips).Generator!.Text);
        batch.Revert(project);
        Assert.Null(project.FindTranscript(alternate.Id));
        Assert.Same(stored, project.FindTranscript(original.Id));

        QuickToolState state = QuickTools.State(QuickTools.AutoSubtitles, project, project.Sequences[0], [], noiseModule: false);
        Assert.Contains(clipHint, ui.QuickReason(state), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("en", "about 2 min", "CPU · 8 threads", "1.5 GB", "Technical details:")]
    [InlineData("es", "unos 2 min", "CPU · 8 hilos", "1,5 GB", "Detalles técnicos:")]
    public void EstimateAndFailureKeepTechnicalDataWhileLocalizingLabels(
        string language, string time, string device, string ram, string details)
    {
        var ui = new AutoSubtitlesText(new UiText(language));
        AiPlan plan = AiHardwarePlan.For(AiMachine.CpuOnly(8_192, 512, 8));
        plan = plan with { Subtitles = new SubtitlesPlan(AiDevice.Cpu, WhisperModel.Small, 8, 1, 0, 1536) };
        AiEstimate estimate = AiEstimator.ForSubtitles(plan, 40) with { Seconds = 120 };
        (string summary, string? warning) = ui.Estimate(plan, estimate);
        Assert.Contains(time, summary, StringComparison.Ordinal);
        Assert.Contains(device, summary, StringComparison.Ordinal);
        Assert.Contains("Whisper small", summary, StringComparison.Ordinal);
        Assert.Contains(ram, warning, StringComparison.Ordinal);
        const string raw = "raw {0} / nguyên gốc";
        string failure = ui.Failure("module", new ModuleException(raw));
        Assert.Contains(details + " " + raw, failure, StringComparison.Ordinal);
    }

    private static Transcript Result(string language, string words) => new(language,
        [new TranscriptSegment(1, 3, words, [])]);

    private static Project MakeProject()
    {
        var media = new MediaRef { Id = "m", Name = "Tấm bia đá", Path = "original/Tấm bia đá.mp4", Duration = S(8),
            FrameRate = Rational.Fps25, HasVideo = true, HasAudio = true, AudioChannels = 2, SampleRate = 48_000, Width = 1920, Height = 1080 };
        var clip = new Clip { Id = "clip", MediaId = media.Id, SourceOut = S(8) };
        var sequence = new Sequence { Id = "s", Name = "Hà Nội", FrameRate = Rational.Fps25,
            VideoTracks = [new Track { Id = "v", Name = "V1", Kind = TrackKind.Video, Clips = [clip] }] };
        return new Project { Id = "p", Name = "Thăng Long", Media = [media], Sequences = [sequence] };
    }
}
