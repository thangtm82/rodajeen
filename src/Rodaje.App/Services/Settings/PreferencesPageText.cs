using Rodaje.App.Localization;
using Rodaje.App.Services.RenderCache;
using Rodaje.App.Services.Shortcuts;
using Rodaje.Engine.Timeline;

namespace Rodaje.App.Services.Settings;

/// <summary>Presentational choices, in the same numeric order used by Preferences. None of these captions are stored.</summary>
internal sealed class PreferencesPageText(UiText locale)
{
    internal string Get(string key) => locale.Get("Preferences.Page." + key);

    internal IReadOnlyList<string> PreviewQualities() => Enum.GetValues<PreviewQuality>()
        .Select(value => locale.Get("Viewer.Quality." + value)).ToArray();

    internal IReadOnlyList<string> ProxyModes() => Enum.GetValues<ProxyUsage>()
        .Select(value => locale.Get("Preferences.Proxy." + (value == ProxyUsage.Auto ? "Automatic" : value.ToString()))).ToArray();

    internal IReadOnlyList<string> TenBitModes() => Choices<TenBitViewer>("TenBit.");

    internal IReadOnlyList<string> HdrModes() => Choices<HdrViewer>("Hdr.");

    internal IReadOnlyList<string> CacheModes() => Choices<RenderCacheMode>("RenderCache.");

    internal IReadOnlyList<string> KeyboardStyles() => Choices<ShortcutPreset>("Keyboard.");

    internal string GpuLabel(int index, string adapterName) => index == 0 ? Get("GpuAuto") : adapterName;

    internal string VideoTrack(int track) => locale.Format("Preferences.Page.VideoTrack", track);

    internal string Freed(long bytes) => locale.Format("Preferences.Page.CacheFreed",
        (bytes / (1024.0 * 1024 * 1024)).ToString("0.##", locale.NumberFormat));

    private string[] Choices<T>(string prefix) where T : struct, Enum =>
        Enum.GetValues<T>().Select(value => Get(prefix + value)).ToArray();
}
