using System.Globalization;
using Rodaje.App.Localization;
using Rodaje.App.Services.Format;
using Rodaje.Engine.Presentation;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;

namespace Rodaje.App.Views.Library;

/// <summary>Los datos de un medio para la columna de la biblioteca (resolución, fps y códec), sin WinUI.</summary>
public static class MediaDetails
{
    /// <summary>Lo que se ve mientras el códec se está leyendo del archivo.</summary>
    public const string Pending = "…";

    private static class Legacy
    {
        internal static readonly UiText Spanish = new("es");
    }

    public static string DurationText(MediaRef media, Subclip? subclip = null) => DurationText(media, subclip, Legacy.Spanish);

    internal static string DurationText(MediaRef media, Subclip? subclip, UiText text)
    {
        ArgumentNullException.ThrowIfNull(media);
        return media.IsStillImage ? text.Get("Library.Media.Image") : Timecode.Format(subclip?.Duration ?? media.Duration);
    }

    /// <summary>«1920×1080», o «—» si es solo audio.</summary>
    public static string Resolution(MediaRef media)
    {
        ArgumentNullException.ThrowIfNull(media);
        return media.HasVideo && media.Width > 0 && media.Height > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{media.Width}×{media.Height}")
            : "—";
    }

    /// <summary>
    /// Si «Generar proxy» aplica al medio: con video, no imagen fija y con el archivo original a mano (sin él no hay
    /// nada de donde sacar la copia ligera).
    /// </summary>
    public static bool CanGenerateProxy(bool isStillImage, bool hasVideo, bool offline) => hasVideo && !isStillImage && !offline;

    /// <summary>«30 fps», «29,97 fps», «23,976 fps»; «—» en una foto o un audio.</summary>
    public static string FrameRate(MediaRef media) => FrameRate(media, Legacy.Spanish);

    internal static string FrameRate(MediaRef media, UiText text) =>
        VideoFrameRate(media) is { } rate ? text.Format("Library.Media.Fps", RateNumber(rate, text.NumberFormat)) : "—";

    internal static Rational? VideoFrameRate(MediaRef media)
    {
        ArgumentNullException.ThrowIfNull(media);
        return media.HasVideo && LibraryFilter.KindOf(media) == LibraryKind.Video ? media.FrameRate : null;
    }

    public static string FrameRate(Rational rate) => RateNumber(rate, SpanishNumbers.Format) + " fps";

    internal static string RateNumber(Rational rate, NumberFormatInfo format)
    {
        double value = rate.ToDouble();
        return value.ToString(Math.Abs(value - Math.Round(value)) < 0.0005 ? "0" : "0.###", format);
    }

    /// <summary>«48 kHz estéreo», «44,1 kHz mono», o «—» si no tiene sonido.</summary>
    public static string Audio(MediaRef media) => Audio(media, Legacy.Spanish);

    internal static string Audio(MediaRef media, UiText text)
    {
        ArgumentNullException.ThrowIfNull(media);
        if (!media.HasAudio || media.SampleRate <= 0)
        {
            return "—";
        }

        string rate = (media.SampleRate / 1000.0).ToString("0.#", text.NumberFormat);
        return media.AudioChannels > 0
            ? text.Format("Library.Media.AudioWithChannels", rate, AudioChannels(media.AudioChannels, text))
            : text.Format("Library.Media.AudioRate", rate);
    }

    internal static string AudioChannels(int count, UiText text) => count switch
    {
        1 => text.Get("Library.Media.Mono"),
        2 => text.Get("Library.Media.Stereo"),
        > 2 => text.Format("Library.Media.Channels", count.ToString("0", text.NumberFormat)),
        _ => text.Get("Library.Media.Audio"),
    };

    internal static string TagsTooltip(string tags, UiText text) => text.Format("Library.Media.TagsTip", tags);

    internal static string DuplicateTooltip(string name, UiText text) => text.Format("Library.Media.DuplicateTip", name);

    // The suggested name can become stored library data. Keep it the same in every UI language.
    internal static string SuggestedSubclipName(string mediaName, Time sourceIn) =>
        $"{mediaName} ({Timecode.Format(sourceIn)})";

    internal static string SubclipTooltip(string name, Time offset, UiText text) =>
        text.Format("Library.Media.SubclipTip", name, Timecode.Format(offset));

    /// <summary>Nombre conocido del códec según FFmpeg (<c>h264</c> → «H.264»); el de FFmpeg en mayúsculas si no se conoce.</summary>
    public static string CodecName(string? ffmpegName)
    {
        if (string.IsNullOrWhiteSpace(ffmpegName))
        {
            return "—";
        }

        return ffmpegName.Trim().ToLowerInvariant() switch
        {
            "h264" => "H.264",
            "hevc" or "h265" => "H.265",
            "av1" => "AV1",
            "vp8" => "VP8",
            "vp9" => "VP9",
            "prores" => "ProRes",
            "dnxhd" => "DNxHD",
            "mpeg2video" => "MPEG-2",
            "mpeg4" => "MPEG-4",
            "mjpeg" => "JPEG",
            "png" => "PNG",
            "webp" => "WebP",
            "gif" => "GIF",
            "bmp" => "BMP",
            "tiff" => "TIFF",
            "aac" => "AAC",
            "mp3" or "mp3float" => "MP3",
            "opus" => "Opus",
            "vorbis" => "Vorbis",
            "flac" => "FLAC",
            "alac" => "ALAC",
            "ac3" => "AC-3",
            "eac3" => "E-AC-3",
            string other when other.StartsWith("pcm_", StringComparison.Ordinal) => "PCM",
            string other => other.ToUpperInvariant(),
        };
    }

    /// <summary>«H.264 · AAC», «PNG», «MP3»: los códecs de video y audio que haya, o <see cref="Pending"/> si aún no se leyeron.</summary>
    public static string Codecs(string? videoCodec, string? audioCodec, bool known)
    {
        if (!known)
        {
            return Pending;
        }

        string[] names = [.. new[] { videoCodec, audioCodec }.Where(c => !string.IsNullOrWhiteSpace(c)).Select(CodecName)];
        return names.Length == 0 ? "—" : string.Join(" · ", names);
    }

    /// <summary>Texto de ayuda con todos los datos del medio, para la ficha o la fila.</summary>
    public static string Summary(MediaRef media, string durationText, string codecs) =>
        Summary(media, durationText, codecs, Legacy.Spanish);

    internal static string Summary(MediaRef media, string durationText, string codecs, UiText text)
    {
        ArgumentNullException.ThrowIfNull(media);
        var parts = new List<string> { durationText };
        if (media.HasVideo)
        {
            parts.Add(Resolution(media));
            if (FrameRate(media, text) is { } fps && fps != "—")
            {
                parts.Add(fps);
            }
        }

        if (Audio(media, text) is { } audio && audio != "—")
        {
            parts.Add(audio);
        }

        if (codecs is { Length: > 0 } && codecs != "—" && codecs != Pending)
        {
            parts.Add(codecs);
        }

        return string.Join(" · ", parts);
    }
}
