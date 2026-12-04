using Rodaje.App.Localization;
using Rodaje.Core.Effects;

namespace Rodaje.App.Services.Tracking;

// Captions and status only; samples, confidence and transform calculations use the original values.
internal static class TrackingText
{
    private const string Prefix = "Inspector.Tracking.";
    private static readonly Lazy<UiText> LegacySpanish = new(() => new UiText("es"));

    internal static UiText Spanish => LegacySpanish.Value;

    internal static string Get(UiText text, string key) => text.Get(Prefix + key);

    internal static string Format(UiText text, string key, params object[] values) =>
        string.Format(text.NumberFormat, Get(text, key), values);

    internal static string Threshold(UiText text, double value) => value.ToString("0.00", text.NumberFormat);

    internal static string Count(UiText text, int count) => count switch
    {
        0 => Get(text, "List.None"),
        1 => Get(text, "List.One"),
        _ => Format(text, "List.Many", count),
    };

    internal static string Note(UiText text, PointTrackKind kind, int frames)
    {
        string shape = Get(text, kind switch
        {
            PointTrackKind.Point => "Kind.Point",
            PointTrackKind.Two => "Kind.Two",
            PointTrackKind.Corners => "Kind.Corners",
            _ => "Kind.Region",
        });
        return frames > 0 ? Format(text, "Note.Frames", shape, Frames(text, frames)) : Format(text, "Note.Empty", shape);
    }

    internal static string RunResult(UiText text, bool forward, bool unsaved, int saved, int frames, int doubtful, int lost, bool gone) =>
        unsaved ? Format(text, "Run.StoppedUnsaved", Frames(text, saved))
        : frames == 0 ? Get(text, "Run.NoFrames")
        : Format(text, forward ? "Run.Forward" : "Run.Back", Frames(text, frames))
            + (doubtful > 0 ? Format(text, "Run.Doubtful", doubtful) : "")
            + (lost > 0 ? Format(text, "Run.Lost", lost) : "")
            + (gone ? Get(text, "Run.Gone") : ".");

    internal static string Graph(UiText text, int frames, int doubtful, int lost) =>
        Format(text, "Graph.Summary", Frames(text, frames), doubtful, lost);

    internal static string Confidence(UiText text, int count) =>
        count == 0 ? Get(text, "Graph.Good") : Format(text, "Graph.Review", count);

    internal static string Applied(UiText text, int keyframes, double zoom) =>
        Format(text, "Apply.Done", keyframes)
        + (zoom > 1.0001 ? Format(text, "Apply.Zoom", (zoom - 1) * 100) : "")
        + (zoom >= TrackApply.MaxStabilizeZoom ? Get(text, "Apply.ZoomLimit") : "");

    private static string Frames(UiText text, int count) =>
        count == 1 ? Get(text, "Frames.One") : Format(text, "Frames.Many", count);
}
