using Rodaje.App.Localization;

namespace Rodaje.App.Services.Collab;

internal sealed class CollabPreferencesText(UiText locale)
{
    private const string Prefix = "Preferences.Collab.";
    internal string Get(string key) => locale.Get(Prefix + key);
    internal string AddressProblem(RelayAddressIssue? issue) => issue is { } reason ? Get("Address." + reason) : "";

    internal string Probe(RelayProbeOutcome outcome) => outcome.Kind switch
    {
        RelayProbeKind.Responded => locale.Format(Prefix + "Responded", outcome.Seconds.ToString("0.0", locale.NumberFormat)),
        RelayProbeKind.UnexpectedStatus => locale.Format(Prefix + "UnexpectedStatus", outcome.Status),
        RelayProbeKind.Timeout => locale.Format(Prefix + "Timeout", outcome.Seconds.ToString("0", locale.NumberFormat)),
        _ => locale.Format(Prefix + "ConnectionFailed", outcome.Detail ?? ""),
    };
}
