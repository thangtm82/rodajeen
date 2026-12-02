using Rodaje.App.Localization;
using Rodaje.App.Services.Settings;
using Rodaje.Core.Timing;
using Rodaje.Engine.Presentation;

namespace Rodaje.App.Views.Player;

internal static class ViewerText
{
    internal static string Quality(PreviewQuality quality, int divisor, UiText text) => quality switch
    {
        PreviewQuality.Full => text.Get("Viewer.Quality.Full"),
        PreviewQuality.Half => text.Get("Viewer.Quality.Half"),
        PreviewQuality.Quarter => text.Get("Viewer.Quality.Quarter"),
        _ => divisor switch
        {
            2 => text.Format("Viewer.Quality.Adaptive", text.Get("Viewer.Quality.Auto"), "½"),
            4 => text.Format("Viewer.Quality.Adaptive", text.Get("Viewer.Quality.Auto"), "¼"),
            _ => text.Get("Viewer.Quality.Auto"),
        },
    };

    internal static string Marks(string name, Time? start, Time? end, UiText text) =>
        text.Format("Viewer.Source.Marks", name, Mark(start), Mark(end));

    internal static string TimeExamples(UiText text) =>
        text.Format("Viewer.Go.Examples", 23.5.ToString("0.0", text.NumberFormat));

    private static string Mark(Time? time) => time is { } t ? Timecode.Format(t) : "—";
}
