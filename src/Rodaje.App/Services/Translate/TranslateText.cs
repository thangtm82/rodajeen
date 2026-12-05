using Rodaje.App.Localization;
using Rodaje.App.Services.Modules;
using Rodaje.Core.Model;
using Rodaje.Media.Ai;
using Rodaje.Modules.Protocol;

namespace Rodaje.App.Services.Translate;

internal sealed class TranslateText(UiText text)
{
    private const string Prefix = "Translate.";

    internal string Get(string key) => text.Get(Prefix + key);
    private string Format(string key, params object[] args) => text.Format(Prefix + key, args);

    internal string Language(TranslationLanguage language) => text.GetOr(Prefix + "Language." + language.Code, language.Name);

    internal string TrackLabel(Track track, int count) =>
        Format(count == 1 ? "TrackOne" : "TrackMany", track.Name.Length == 0 ? Get("Track") : track.Name, count);

    internal string Translating(int count, TranslationLanguage target) =>
        Format(count == 1 ? "RunningOne" : "RunningMany", count, Language(target));

    internal string Untranslated(int count) => Format(count == 1 ? "UntranslatedOne" : "UntranslatedMany", count);

    internal string Failure(Exception error, string? moduleName = null)
    {
        string name = moduleName ?? Get("ModuleName");
        return error switch
        {
            TranslationException { Failure: TranslationFailure.NotInstalled } => Get("NotInstalled"),
            TranslationException { Failure: TranslationFailure.ModelMissing } => Get("ModelMissing"),
            TranslationException { Failure: TranslationFailure.NoSegments } => Get("NoSegments"),
            TranslationException { Failure: TranslationFailure.InvalidSegment } => Get("InvalidSegment"),
            TranslationException { Failure: TranslationFailure.UnexpectedSegment } => Get("UnexpectedSegment"),
            TranslationException { Failure: TranslationFailure.MissingSegments, Count: var count } =>
                Format(count == 1 ? "MissingOne" : "MissingMany", count),
            ModuleHungException => Format("ModuleHung", name),
            ModuleExitedException { ExitCode: null } or ModuleProtocolException { InnerException: TimeoutException } =>
                Format("ModuleStart", name, error.InnerException is System.ComponentModel.Win32Exception why ? why.Message : error.Message),
            ModuleExitedException { ExitCode: { } code } => Format("ModuleExit", name, code),
            ModuleVersionException => Format("ModuleVersion", name),
            ModuleProtocolException => Format("ModuleProtocol", name),
            ModuleDisconnectedException => Format("ModuleDisconnected", name),
            ModuleException { Code: ErrorCodes.OutOfMemory } => Format("ModuleMemory", name),
            ModuleException { Code: "not-installed" } => Get("NotInstalled"),
            TranslationException or ModuleException => Format("FailureDetails", error.Message),
            _ => Get("Failed"),
        };
    }

    internal (string Summary, string? Warning) Advice(AiPlan plan, AiEstimate estimate)
    {
        TranslatePlan run = plan.Translate;
        string device = run.GpuLayers >= AiHardwarePlan.AllLayers ? Get("EstimateGpu")
            : run.GpuLayers > 0 ? Format("EstimateHybrid", run.GpuLayers, AiHardwarePlan.TranslateLayers)
            : Format(run.Threads == 1 ? "EstimateCpuOne" : "EstimateCpuMany", run.Threads);
        string summary = text.Format("AiEstimate.Summary", AiEstimateText.Duration(text, estimate.Seconds), device);
        if (!estimate.Measured) summary += " " + text.Get("AiEstimate.Unmeasured");
        string? warning = estimate.Warning is null ? null
            : Format("EstimateWarning", Ram(run.RamMb), Ram(plan.Machine.RamFreeMb));
        if (warning is not null && estimate.Alternative is not null) warning += " " + Get("EstimateAlternative");
        return (summary, warning);
    }

    private string Ram(int mb) => mb >= 1024
        ? (mb / 1024.0).ToString("0.#", text.NumberFormat) + " GB"
        : mb.ToString(text.NumberFormat) + " MB";
}
