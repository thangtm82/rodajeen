using System.Globalization;
using System.Text;
using Rodaje.App.Localization;
using Rodaje.Core.Interchange;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;

namespace Rodaje.App.Services.Interchange;

// Only the report presentation gets a locale. Timeline files and original diagnostics remain unchanged.
internal static class InterchangeUiText
{
    private const string Prefix = "Interchange.";

    internal static string Get(UiText text, string key) => text.Get(Prefix + key);

    internal static string Format(UiText text, string key, params object[] args) => text.Format(Prefix + key, args);

    internal static string ImportResult(UiText text, string name, int clips, int issues, bool placedCompound)
    {
        string imported = placedCompound
            ? Format(text, clips == 1 ? "ImportedOne" : "ImportedMany", name, clips)
            : Format(text, "ImportedSequenceOnly", name);
        return issues == 0 ? imported
            : imported + " " + Format(text, issues == 1 ? "IssueOne" : "IssueMany", issues);
    }

    internal static IReadOnlyList<string> Summary(UiText text, InterchangeReport report) =>
        [.. report.Issues.GroupBy(i => (i.Severity, i.Kind, i.Message))
            .OrderByDescending(group => group.Key.Severity)
            .ThenBy(group => group.Key.Kind)
            .Select(group => group.Count() == 1
                ? Format(text, "SummaryOne", Severity(text, group.Key.Severity), Message(text, group.First()))
                : Format(text, "SummaryMany", Severity(text, group.Key.Severity), group.Count(), Message(text, group.First())))];

    internal static string Report(UiText text, InterchangeReport report, Sequence sequence, InterchangeOptions options)
    {
        Func<Time, string> formatTime = InterchangeService.ReportTimeFormatter(sequence, options, text.NumberFormat);
        var result = new StringBuilder();
        foreach (InterchangeIssue issue in report.Issues.OrderBy(i => i.Time?.Ticks ?? long.MinValue))
        {
            if (issue.Time is { } time)
            {
                result.Append(formatTime(time)).Append("  ");
            }

            result.AppendLine(issue.Name.Length > 0
                ? Format(text, "IssueNamed", Severity(text, issue.Severity), issue.Name, Message(text, issue))
                : Format(text, "IssueUnnamed", Severity(text, issue.Severity), Message(text, issue)));
        }

        return result.ToString();
    }

    private static string Message(UiText text, InterchangeIssue issue)
    {
        if (issue.Diagnostic is not { Code: not InterchangeDiagnosticCode.Unknown } diagnostic)
        {
            return issue.Message;
        }

        string template = text.GetOr(Prefix + "Diagnostic." + diagnostic.Code, "");
        return template.Length == 0 ? issue.Message
            : string.Format(CultureInfo.InvariantCulture, template, diagnostic.Value, diagnostic.SecondValue, diagnostic.ThirdValue);
    }

    private static string Severity(UiText text, IssueSeverity severity) => Get(text, severity switch
    {
        IssueSeverity.Info => "Severity.Info",
        IssueSeverity.Approximate => "Severity.Approximate",
        _ => "Severity.Lost",
    });
}
