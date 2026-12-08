using Rodaje.App.Localization;
using Rodaje.Media;

namespace Rodaje.App.Views.Player;

internal sealed record PlayerFailure(string Diagnostic, bool FfmpegUnavailable)
{
    internal static PlayerFailure From(Exception error) =>
        new($"{error.Message} ({error.GetType().Name})", error is FfmpegNotFoundException);

    internal string Status(UiText text, bool windows)
    {
        if (!FfmpegUnavailable)
        {
            return text.Format("Viewer.Error", Diagnostic);
        }

        string fix = windows
            ? text.Format("Viewer.Ffmpeg.FixWindows", @"powershell -NoProfile -ExecutionPolicy Bypass -File .\build\preparar-entorno.ps1 -SoloFFmpeg")
            : text.Get("Viewer.Ffmpeg.FixLinux");
        return text.Format("Viewer.Error", text.Get("Viewer.Ffmpeg.Unavailable") + " " + fix);
    }
}
