using Rodaje.App.Localization;
using Rodaje.App.Services.Modules;
using Rodaje.App.Services.Operations;
using Rodaje.Media.Ai;
using Rodaje.Modules.Protocol;

namespace Rodaje.App.Views.Analysis;

internal sealed class NoiseReductionText(UiText locale)
{
    internal string Get(string key) => locale.Get("Analysis.Noise." + key);

    internal string Format(string key, params object[] values) => locale.Format("Analysis.Noise." + key, values);

    internal string Intensity(double value) => value >= NoiseReduction.MaxReductionDb
        ? Get("Unlimited") : Format("Limited", value.ToString("0", locale.NumberFormat));

    internal string Ready(int successful) => successful == 1 ? Get("ReadyOne") : Format("ReadyMany", successful);

    internal string Summary(int done, IReadOnlyList<string> skipped)
    {
        string reasons = string.Join(" ", skipped.GroupBy(reason => reason, StringComparer.Ordinal)
            .Select(group => group.Count() == 1 ? group.Key : Format("Repeated", group.Key, group.Count())));
        if (done == 0)
        {
            return reasons;
        }

        string head = Format(done == 1 ? "DoneOne" : "DoneMany", done);
        return skipped.Count == 0 ? head : Format("Partial", head, skipped.Count, reasons);
    }

    internal string? Estimate(AiEstimate? estimate)
    {
        if (estimate is null)
        {
            return null;
        }

        string summary = double.IsFinite(estimate.Seconds) && estimate.Seconds >= 0 && estimate.Seconds < int.MaxValue - 1d
            ? Format("Estimate", OperationText.Duration(TimeSpan.FromSeconds(estimate.Seconds))) : Get("EstimateUnknown");
        return estimate.Measured ? summary : summary + " " + Get("Unmeasured");
    }

    internal ModuleActivityView Activity(ModuleJob? job, bool cancelRequested, string working)
    {
        ModuleActivityView view = ModuleActivity.Describe(job, cancelRequested, working);
        if (cancelRequested || job?.IsCancelling == true)
        {
            return view with { Text = Get("Cancelling") };
        }

        return job is null || (job.State == ModuleJobState.Waiting && job.Stage is null)
            ? view with { Text = Get("Starting") } : view;
    }

    internal string ModuleFailure(string name, ModuleException error) => error switch
    {
        ModuleHungException => Format("ModuleHung", name),
        ModuleExitedException { ExitCode: null } or ModuleProtocolException { InnerException: TimeoutException } =>
            Format("ModuleStartFailed", name, error.InnerException is System.ComponentModel.Win32Exception why ? why.Message : error.Message),
        ModuleExitedException { ExitCode: { } code } => Format("ModuleExited", name, code),
        ModuleVersionException => Format("ModuleVersion", name),
        ModuleProtocolException => Format("ModuleProtocol", name),
        ModuleDisconnectedException => Format("ModuleDisconnected", name),
        { Code: ErrorCodes.OutOfMemory } => Format("ModuleMemory", name),
        { Code: "not-installed" } => locale.Get("Analysis.Quick.NeedsAudioModule"),
        _ => Format("ModuleFailed", name, error.Message),
    };
}
