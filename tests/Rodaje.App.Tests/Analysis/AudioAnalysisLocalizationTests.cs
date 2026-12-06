using Rodaje.Analysis;
using Rodaje.Analysis.Ducking;
using Rodaje.Analysis.Rhythm;
using Rodaje.Analysis.Silence;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Modules;
using Rodaje.App.Views.Analysis;
using Rodaje.Core.Commands;
using Rodaje.Core.Timing;

namespace Rodaje.App.Tests.Analysis;

public sealed class AudioAnalysisLocalizationTests
{
    [Theory]
    [InlineData("en", "1 section to remove; clip duration goes from 4.25 s to 3.75 s. Detection: Giọng đọc.", "Tempo: 119.5 BPM · 2 beats.")]
    [InlineData("es", "1 tramo; el clip pasa de 4,25 s a 3,75 s. Detección: Giọng đọc.", "Tempo: 119,5 BPM · 2 pulsos.")]
    public void AudioAnalysisUsesUiDecimalSeparatorsAndPreservesTechnicalDetails(string locale, string silence, string tempo)
    {
        var text = new AudioAnalysisText(new UiText(locale));
        var result = new SilenceAnalysis([new TimeRange(2, 2.5)], [new TimeRange(2, 2.5)], -20, -55, 4.25);
        Assert.Equal(silence, text.SilenceResult(result, "Giọng đọc"));
        Assert.Equal(tempo, text.BeatResult(new BeatAnalysis([0.25, 0.75], 119.5, 4.25)));
        Assert.Equal(text.Get("Rhythm.NoBeats"), text.BeatResult(new BeatAnalysis([], 0, 4.25)));
        Assert.Contains("Tấm bia bạc.wav {0}", text.AudioReadError("Tấm bia bạc.wav {0}"), StringComparison.Ordinal);
        Assert.Equal(0.5, result.CutSeconds);
    }

    [Theory]
    [InlineData("en", "Voice-band energy", "Audio IA Việt: Silero voice activity detection", "Remove silence")]
    [InlineData("es", "Energía en la banda de voz", "Audio IA Việt: voz con Silero VAD", "Quitar silencios")]
    public async Task FallbackAndHistoryAreLocalizedWithoutChangingTheLegacyDescription(string locale, string band, string silero, string history)
    {
        UiText ui = new(locale);
        var text = new AudioAnalysisText(ui);
        await using ModuleManager manager = new(new ModuleManagerOptions());
        var detector = new ModuleVoiceDetector(manager, new EnergyVoiceDetector());
        IVoiceActivitySession session = detector.Begin(48_000, 2);
        _ = await session.FinishAsync();
        Assert.Equal("Energía en la banda de voz", session.MethodName);
        Assert.Equal(band, detector.DisplayMethod(session, text));
        Assert.Equal(silero, text.SileroMethod("Audio IA Việt"));

        SequenceEditCommand command = Edits.RemoveSilences("seq", "clip", [(Time.FromSeconds(2), Time.FromSeconds(2.5))], ripple: false);
        Assert.Equal("Quitar silencios", command.Description);
        Assert.Equal(history, HistoryText.CommandCaption(command).Display(ui, command.Description));
    }

    [Theory]
    [InlineData("en", "Voice on “Giọng đọc”", "1 speech region; lower the music by 12 dB. Detection: VAD.", "Duck music under voice")]
    [InlineData("es", "Voz en «Giọng đọc»", "1 tramo de voz; la música baja 12 dB. Detección: VAD.", "Bajar música bajo la voz")]
    public void DuckingLocalizesTheReductionAndTrackLabelButKeepsTheCommandDescription(
        string locale, string track, string result, string history)
    {
        var ui = new UiText(locale);
        var text = new AudioAnalysisText(ui);
        Assert.Equal(track, text.VoiceTrack("Giọng đọc"));
        Assert.Equal(result, text.DuckingResult(1, -12, "VAD"));
        Assert.Contains("VAD", text.DuckingResult(0, -12, "VAD"), StringComparison.Ordinal);
        SequenceEditCommand command = Edits.Duck("seq", ["music"], [(Time.Zero, -12d)]);
        Assert.Equal("Bajar música bajo la voz", command.Description);
        Assert.Equal(history, HistoryText.CommandCaption(command).Display(ui, command.Description));
    }
}
