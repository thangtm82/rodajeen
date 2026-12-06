using Rodaje.Analysis.Rhythm;
using Rodaje.Analysis.Silence;
using Rodaje.App.Localization;

namespace Rodaje.App.Views.Analysis;

/// <summary>Display-only text. Analysis inputs and editing commands remain locale-independent.</summary>
internal sealed class AudioAnalysisText(UiText locale)
{
    internal string Get(string key) => locale.Get("Analysis.Audio." + key);

    internal string Seconds(double seconds) => string.Create(locale.NumberFormat, $"{seconds:0.0#} s");

    internal string SilenceResult(SilenceAnalysis result, string method) =>
        locale.Format("Analysis.Audio.Silence." + (result.Cuts.Count == 1 ? "OneCut" : "Cuts"),
            result.Cuts.Count, Seconds(result.Duration), Seconds(result.Duration - result.CutSeconds), method);

    internal string BeatResult(BeatAnalysis result) => result.Beats.Count == 0
        ? Get("Rhythm.NoBeats")
        : locale.Format("Analysis.Audio.Rhythm." + (result.Beats.Count == 1 ? "OneBeat" : "Beats"),
            result.Bpm.ToString("0.0", locale.NumberFormat), result.Beats.Count);

    internal string FitLabel(int count) => count == 1 ? Get("Rhythm.FitOne") : locale.Format("Analysis.Audio.Rhythm.FitMany", count);

    internal string FitResult(int count) => count == 1 ? Get("Rhythm.FitDoneOne") : locale.Format("Analysis.Audio.Rhythm.FitDoneMany", count);

    internal string AudioReadError(string detail) => locale.Format("Analysis.Audio.ReadError", detail);

    internal string SileroMethod(string moduleName) => locale.Format("Analysis.Audio.Silence.Silero", moduleName);
}
