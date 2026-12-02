using Rodaje.App.Localization;
using Rodaje.App.Services;

namespace Rodaje.App.Views.Timeline.Logic;

internal static class TimelineToolbarText
{
    internal static string Gap(TimelineGapBehavior mode, UiText text) => text.Get(mode switch
    {
        TimelineGapBehavior.LeaveGaps => "Timeline.Toolbar.Gap.LeaveGaps",
        TimelineGapBehavior.MagneticMainTrack => "Timeline.Toolbar.Gap.MagneticMainTrack",
        TimelineGapBehavior.GlobalRipple => "Timeline.Toolbar.Gap.GlobalRipple",
        _ => throw new ArgumentOutOfRangeException(nameof(mode)),
    });

    internal static string Ripple(RippleMode mode, UiText text) => text.Get(mode switch
    {
        RippleMode.AffectedTracks => "Timeline.Toolbar.Ripple.AffectedTracks",
        RippleMode.AllTracks => "Timeline.Toolbar.Ripple.AllTracks",
        RippleMode.AllTracksAndMarkers => "Timeline.Toolbar.Ripple.AllTracksAndMarkers",
        _ => throw new ArgumentOutOfRangeException(nameof(mode)),
    });

    internal static string GapHelp(TimelineGapBehavior mode, UiText text) =>
        text.Format("Timeline.Toolbar.SelectionHelp", Gap(mode, text), text.Get("Timeline.Toolbar.Gap.Help"));

    internal static string RippleHelp(RippleMode mode, UiText text) =>
        text.Format("Timeline.Toolbar.SelectionHelp", Ripple(mode, text), text.Get("Timeline.Toolbar.Ripple.Help"));
}
