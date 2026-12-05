using Rodaje.App.Localization;
using Rodaje.App.Services.Packages;
using Rodaje.Packages;

namespace Rodaje.App.Views.Library.Logic;

internal static class LibrarySoundCommands
{
    public static bool InsertsAtCursorOnDoubleTap(ItemKind kind) => kind == ItemKind.Sound;

    public static (string Text, string Glyph) Preview(UiText text, bool playing) =>
        playing ? (Get(text, "Stop"), "\uE71A") : (Get(text, "Listen"), "\uE768");

    internal static string Get(UiText text, string key) => text.Get("Library.Sound." + key);

    internal static string Technical(UiText text, string detail) => text.Format("Library.Sound.Technical", detail);

    internal static string Issue(UiText text, SoundIssue? issue, string fallback) => issue?.Kind switch
    {
        SoundIssueKind.InvalidReference => Get(text, "InvalidReference"),
        SoundIssueKind.MissingPackage => text.Format("Library.Sound.MissingPackage", issue.Name!),
        SoundIssueKind.MissingSound => text.Format("Library.Sound.MissingSound", issue.Name!),
        SoundIssueKind.Unreadable => text.Format("Library.Sound.Unreadable", issue.Name!, issue.Detail!),
        _ => fallback,
    };
}
