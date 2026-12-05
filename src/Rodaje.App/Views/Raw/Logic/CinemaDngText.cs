using Rodaje.App.Localization;

namespace Rodaje.App.Views.Raw;

/// <summary>Import captions only. Folder names, camera metadata and codec names are kept as data.</summary>
internal sealed class CinemaDngText(UiText text)
{
    internal static CinemaDngText Current => new(UiText.Current);

    internal string Get(string key) => text.Get("Raw.Import." + key);

    internal string Format(string key, params object[] args) => text.Format("Raw.Import." + key, args);

    internal string Cancel => text.Get("Operation.Cancel");

    internal string Exposure(double value) => Format("ExposureValue", value.ToString("+0.0;−0.0;0", text.NumberFormat));

    internal string Source(CinemaDngFolder sequence)
    {
        string summary = Format("Source", sequence.Name, Frames(sequence.Frames.Count));
        return sequence.Audio is null ? summary : summary + " " + Format("SourceAudio", Path.GetFileName(sequence.Audio));
    }

    internal string DevelopPath(CinemaDngDevelopPath path) => Get(path switch
    {
        CinemaDngDevelopPath.Cpu => "DevelopCpu",
        CinemaDngDevelopPath.Gpu => "DevelopGpu",
        _ => "DevelopPending",
    });

    internal string Result(string source, CinemaDngResult result)
    {
        double fps = (double)result.RateNumerator / result.RateDenominator;
        string camera = result.Camera.Length > 0 ? Format("ResultCamera", result.Camera) : "";
        string summary = Format("ResultFormat", source, Frames(result.Frames), result.Width, result.Height,
            fps.ToString("0.###", text.NumberFormat), camera);
        string timing = Format("ResultTiming", result.Developer, result.MillisecondsPerFrame.ToString("0", text.NumberFormat),
            result.MegabytesPerFrame.ToString("0.#", text.NumberFormat));
        return summary + " " + timing;
    }

    private string Frames(int count) => Format(count == 1 ? "OneFrame" : "ManyFrames", count);
}
