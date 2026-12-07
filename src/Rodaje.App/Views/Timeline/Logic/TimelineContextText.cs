using Rodaje.App.Localization;

namespace Rodaje.App.Views.Timeline.Logic;

internal static class TimelineContextText
{
    internal static string Breadcrumb(UiText text, string name, int depth) =>
        name.Length > 0 ? name : text.Format("Timeline.Context.Sequence", depth + 1);

    internal static (string Visible, string Accessible) Angle(UiText text, string? mediaName, int index, bool active)
    {
        int number = index + 1;
        string name = mediaName is { Length: > 0 } ? mediaName : text.Format("Timeline.Context.Camera", number);
        string state = text.Get(active ? "Timeline.Context.Active" : "Timeline.Context.Inactive");
        return (text.Format("Timeline.Context.AngleVisible", number, name),
            text.Format("Timeline.Context.AngleAccessible", number, name, state));
    }
}
