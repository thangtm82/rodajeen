using Rodaje.App.Localization;
using Rodaje.App.Services.Modules;
using Rodaje.App.Views.Analysis;
using Rodaje.Media.Ai;
using Rodaje.Modules.Protocol;

namespace Rodaje.App.Views.Subtitles;

internal sealed class AutoSubtitlesText(UiText text)
{
    private const string Prefix = "Subtitles.Auto.";

    internal string Get(string key) => text.Get(Prefix + key);
    internal string Format(string key, params object[] args) => text.Format(Prefix + key, args);

    internal string Language(string id) => id switch
    {
        "auto" => Get("Language.Auto"),
        "es" or "en" or "pt" => Get("Language." + id),
        _ => id,
    };

    internal string Result(TranscriptionDraft draft, string selected, int clips, bool fromStored, string? detected)
    {
        if (draft.Cues.Count == 0)
        {
            return Get(clips == 1 ? "NoSpeechOne" : "NoSpeechMany");
        }

        var lines = new List<string>
        {
            draft.Cues.Count == 1 ? Get("ResultOne") : Format("ResultMany", draft.Cues.Count),
            Format("DraftLanguage", Language(draft.Language)),
        };
        if (fromStored) lines.Add(Get("Stored"));
        if (draft.Language == "auto" && !string.IsNullOrWhiteSpace(detected) && detected != "auto")
        {
            lines.Add(Format("FirstDetection", Language(detected)));
        }

        if (!string.Equals(selected, draft.Language, StringComparison.Ordinal))
        {
            lines.Add(Format("NextRequest", Language(selected)));
        }

        return string.Join(" ", lines);
    }

    internal string Activity(ModuleJob? job, bool cancelling) => Get(cancelling || job?.IsCancelling == true
        ? "Cancelling"
        : job is null ? "Starting" : job.State == ModuleJobState.Waiting ? "Waiting" : "Transcribing");

    internal string Failure(string moduleName, Exception ex) => ex switch
    {
        ModuleHungException => Format("FailedHung", moduleName),
        ModuleExitedException { ExitCode: null } or ModuleProtocolException { InnerException: TimeoutException } =>
            Format("FailedStart", moduleName, ex.InnerException is System.ComponentModel.Win32Exception why ? why.Message : ex.Message),
        ModuleExitedException { ExitCode: { } code } => Format("FailedExit", moduleName, code),
        ModuleVersionException => Format("FailedVersion", moduleName),
        ModuleProtocolException => Format("FailedProtocol", moduleName),
        ModuleDisconnectedException => Format("FailedDisconnect", moduleName),
        ModuleException { Code: ErrorCodes.OutOfMemory } => Format("FailedMemory", moduleName),
        _ => Format("Failed", ex.Message),
    };

    internal (string Summary, string? Warning) Estimate(AiPlan plan, AiEstimate estimate)
    {
        SubtitlesPlan run = plan.Subtitles;
        string model = AiEstimator.ModelName(run.Model);
        string device = run.Device == AiDevice.Gpu ? "GPU" : Format("EstimateThreads", run.Threads);
        string summary = Format("Estimate", EstimateTime(estimate.Seconds), device, model);
        if (!estimate.Measured) summary += " " + Get("EstimateUnmeasured");
        string? warning = estimate.Warning is null
            ? null : Format("EstimateMemory", model, Ram(run.RamMb), Ram(plan.Machine.RamFreeMb));
        if (warning is not null && estimate.Alternative is not null) warning += " " + Get("EstimateTryBase");
        return (summary, warning);
    }

    private string Ram(int mb) => mb >= 1024
        ? (mb / 1024.0).ToString("0.#", text.NumberFormat) + " GB"
        : mb.ToString(text.NumberFormat) + " MB";

    private string EstimateTime(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0) return Get("EstimateUnknown");
        if (seconds < 10) return Get("EstimateFew");
        if (seconds < 90) return Format("EstimateSeconds", Math.Round(seconds / 5) * 5);
        double minutes = seconds / 60;
        if (minutes < 60) return Format("EstimateMinutes", Math.Round(minutes));
        int hours = (int)(minutes / 60);
        int rest = (int)Math.Round((minutes - hours * 60) / 10) * 10;
        if (rest == 60) (hours, rest) = (hours + 1, 0);
        return rest == 0 ? Format("EstimateHours", hours) : Format("EstimateHoursMinutes", hours, rest);
    }

    internal string QuickLabel(QuickTool tool) => tool.ActionId == QuickTools.AutoSubtitles ? Get("Title") : tool.Label;
    internal string QuickHelp(QuickTool tool) => tool.ActionId == QuickTools.AutoSubtitles ? Get("QuickHelp") : tool.Help;
    internal string? QuickReason(QuickToolState state) => state.ReasonKey is { } key ? Get(key) : state.Reason;
}
