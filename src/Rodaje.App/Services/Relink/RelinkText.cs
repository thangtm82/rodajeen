using Rodaje.App.Localization;
using Rodaje.Core.Editing;
using Rodaje.Core.Model;

namespace Rodaje.App.Services.Relink;

// The path is displayed exactly as stored or proposed. Nothing here resolves or opens it.
internal sealed class RelinkText(UiText text)
{
    private const string Prefix = "Shell.Relink.";

    internal string Get(string key) => text.Get(Prefix + key);

    internal string Format(string key, params object[] args) => text.Format(Prefix + key, args);

    internal string Name(MediaRef media)
    {
        string name = MediaRelinkService.DisplayName(media, out bool unnamed);
        return unnamed ? Get("Unnamed") : name;
    }

    internal string MissingBody(IReadOnlyList<MediaRef> missing) =>
        missing.Count == 1 ? Format("MissingBodyOne", Name(missing[0])) : Format("MissingBodyMany", missing.Count);

    internal (string Status, string Path) Candidate(RelinkMatch match) =>
        (Get(match.NeedsConfirmation ? "RenamedReview" : "SameNameReview"), match.Path);

    internal string Ready(int pending, int proposed, int total)
    {
        var parts = new List<string>(2);
        if (pending > 0) parts.Add(Format("ReadyCount", pending, total));
        if (proposed > 0) parts.Add(Format("ConfirmCount", proposed));
        return string.Join(" ", parts);
    }

    internal string Problem(RelinkProblem? problem) => problem?.Code switch
    {
        null => Get("InvalidFile"),
        RelinkProblemCode.NoDuration => Get("Problem.NoDuration"),
        RelinkProblemCode.NoVideo or RelinkProblemCode.NoAudio =>
            Format("Problem." + problem.Code, problem.Name ?? "", problem.Track ?? ""),
        RelinkProblemCode.TimecodeTooLate or RelinkProblemCode.TakenPending or RelinkProblemCode.TakenLinked or RelinkProblemCode.Unreadable =>
            Format("Problem." + problem.Code, problem.Name ?? ""),
        RelinkProblemCode.TooShort => Format("Problem.TooShort",
            problem.Duration?.ToSeconds().ToString("0.##", text.NumberFormat) ?? "",
            problem.Name ?? "",
            problem.Required?.ToSeconds().ToString("0.##", text.NumberFormat) ?? ""),
        _ => Format("InvalidFileDetails", problem.Raw),
    };

    internal string SearchComplete(RelinkSearchResult result, int proposed, int left)
    {
        var parts = new List<string>
        {
            left == 0 && proposed == 0 ? Get("FoundAll") : Format("FoundCount", result.Found.Count),
        };
        int toConfirm = result.Found.Count(m => m.NeedsConfirmation);
        if (toConfirm > 0) parts.Add(Format("ConfirmCount", toConfirm));
        if (left > 0) parts.Add(Format("RemainingCount", left));
        if (result.Truncated) parts.Add(Format("Truncated", result.FilesScanned));
        return string.Join(" ", parts);
    }
}
