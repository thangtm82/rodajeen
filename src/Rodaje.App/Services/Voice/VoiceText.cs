using Rodaje.App.Localization;
using Rodaje.Media.Ai;
using Rodaje.Modules.Protocol;

namespace Rodaje.App.Services.Voice;

// Only captions use the session locale. Module-provided speaker names, IDs and request settings are not rewritten.
internal sealed class VoiceText(UiText text)
{
    private const string Prefix = "Voice.";

    internal string Get(string key) => text.Get(Prefix + key);

    internal string Format(string key, params object[] args) => text.Format(Prefix + key, args);

    internal string Language(VoiceLanguage language) =>
        text.GetOr(Prefix + "Language." + language.Id, language.Name);

    internal string Speaker(VoiceInfo voice) => voice.Gender switch
    {
        "f" => Format("Female", voice.Name),
        "m" => Format("Male", voice.Name),
        _ => voice.Name,
    };

    internal string Speed(double value) => Format("SpeedValue", value.ToString("0.00", text.NumberFormat));

    internal string Pitch(double value) => Format("PitchValue", value.ToString("+0.#;-0.#;0", text.NumberFormat));

    internal string Seconds(double value) => Format("Seconds", value.ToString("0.0#", text.NumberFormat));

    internal string Ready(double seconds) => Format("Ready", seconds.ToString("0.0", text.NumberFormat));

    internal string Failure(Exception error, bool readingVoices) => error switch
    {
        VoiceException { Failure: not VoiceFailure.Unknown } voice => Get(voice.Failure.ToString()),
        ModuleException { Code: "not-installed" } => Get("NotInstalled"),
        ModuleException or VoiceException => Format(readingVoices ? "ReadDetails" : "FailedDetails", error.Message),
        _ => Get(readingVoices ? "ReadFailed" : "Failed"),
    };

    internal string Advice(AiEstimate estimate, int threads)
    {
        string device = Format(threads == 1 ? "EstimateCpuOne" : "EstimateCpuMany", threads);
        string summary = text.Format("AiEstimate.Summary", AiEstimateText.Duration(text, estimate.Seconds), device);
        return estimate.Measured ? summary : summary + " " + text.Get("AiEstimate.Unmeasured");
    }
}
