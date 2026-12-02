using Rodaje.App.Localization;
using Rodaje.Core.Model;

namespace Rodaje.App.Views.Timeline.Logic;

internal static class TrackHeaderText
{
    internal static IReadOnlyList<(string Key, int? Height)> Heights { get; } =
    [
        ("Timeline.Track.Height.Compact", 32),
        ("Timeline.Track.Height.Normal", null),
        ("Timeline.Track.Height.Tall", 96),
        ("Timeline.Track.Height.ExtraTall", 160),
    ];

    internal static string Gain(double db, UiText text)
    {
        string value = db <= ClipDecorations.MinEnvelopeDb ? "−∞"
            : (db > 0 ? "+" : db < 0 ? "−" : "") + Math.Abs(db).ToString("0.0", text.NumberFormat);
        return text.Format("Timeline.Track.Gain", value);
    }

    internal static string Caption(TrackRow row, bool magnetic, UiText text)
    {
        string typeKey = row.Kind == TrackKind.Audio
            ? (row.Track.Solo ? "Timeline.Track.Caption.AudioSolo" : "Timeline.Track.Caption.Audio")
            : row.IsMain
                ? (magnetic ? "Timeline.Track.Caption.MainMagnetic" : "Timeline.Track.Caption.MainFree")
                : row.Track.Role == TrackRoles.Subtitles ? "Timeline.Track.Caption.Subtitles" : "Timeline.Track.Caption.VideoFree";
        string caption = text.Get(typeKey);
        return row.Track.Locked ? text.Format("Timeline.Track.Caption.Locked", caption) : caption;
    }
}
