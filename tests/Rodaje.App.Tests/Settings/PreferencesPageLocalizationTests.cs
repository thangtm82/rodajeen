using Rodaje.App.Localization;
using Rodaje.App.Services.Inspector;
using Rodaje.App.Services.RenderCache;
using Rodaje.App.Services.Settings;
using Rodaje.App.Services.Shortcuts;
using Rodaje.App.Tests.Support;
using Rodaje.App.Views.Preferences;
using Rodaje.Engine.Timeline;

namespace Rodaje.App.Tests.Settings;

public sealed class PreferencesPageLocalizationTests
{
    [Theory]
    [InlineData("en", "1.5", "Freed 1.5 GB.", "Automatic (most powerful)", "Half", "Off", "Classic style")]
    [InlineData("es", "1,5", "Liberados 1,5 GB.", "Automática (la más potente)", "Mitad", "Apagado", "Estilo Clásico")]
    public void DisplayChangesButHardwarePathsNumbersAndSelectionsRoundTrip(
        string language, string decimalText, string freed, string automatic, string preview, string cache, string keyboard)
    {
        var ui = new UiText(language);
        var display = new PreferencesPageText(ui);
        string[] gpus = ["Adapter A", "Adapter B"];
        const string savedGpu = "Máy đồ họa {0}";
        IReadOnlyList<string> options = PreferencesViewModel.GpuAdapterOptions(gpus, savedGpu);
        Assert.Equal(automatic, display.GpuLabel(0, options[0]));
        Assert.Equal("Adapter A", display.GpuLabel(1, options[1]));
        Assert.Equal(savedGpu, display.GpuLabel(3, options[3]));
        Assert.Equal("Video 3", display.VideoTrack(3));
        Assert.Equal(preview, display.PreviewQualities()[(int)PreviewQuality.Half]);
        Assert.Equal(cache, display.CacheModes()[(int)RenderCacheMode.Off]);
        Assert.Equal(keyboard, display.KeyboardStyles()[(int)ShortcutPreset.Classic]);
        Assert.All(display.TenBitModes(), caption => Assert.False(string.IsNullOrWhiteSpace(caption)));
        Assert.All(display.HdrModes(), caption => Assert.False(string.IsNullOrWhiteSpace(caption)));
        Assert.Equal(3, display.ProxyModes().Count);
        Assert.Equal(freed, display.Freed(3L * 1024 * 1024 * 1024 / 2));
        Assert.Equal(decimalText, TypedNumber.Format(1.5, 1, ui.NumberFormat));
        Assert.Equal(1.5, TypedNumber.Parse("1,5"));
        Assert.Equal(1.5, TypedNumber.Parse("1.5"));

        using var root = new TempDirectory();
        string path = root.File(SettingsStore.FileName);
        var store = new SettingsStore(path);
        var model = new PreferencesViewModel(store.Current)
        {
            GpuAdapter = options[3],
            PreviewQuality = PreviewQuality.Half,
            RenderCacheMode = RenderCacheMode.Off,
            RenderCacheCapGb = TypedNumber.Parse(decimalText)!.Value,
            ShortcutPreset = ShortcutPreset.Classic,
            ProxyUsage = ProxyUsage.Never,
            PathMappings = @"D:\Dữ liệu | /mnt/Dữ liệu",
        };
        model.SetLinkedAudioVideoTracks([1, 3]);
        store.Current.UiLanguage = language;
        Assert.True(store.SaveIfChanged());

        var reread = new SettingsStore(path);
        Assert.Null(reread.LoadIssue());
        var same = new PreferencesViewModel(reread.Current);
        Assert.Equal(savedGpu, same.GpuAdapter);
        Assert.Equal(PreviewQuality.Half, same.PreviewQuality);
        Assert.Equal(RenderCacheMode.Off, same.RenderCacheMode);
        Assert.Equal(1.5, same.RenderCacheCapGb);
        Assert.Equal(ShortcutPreset.Classic, same.ShortcutPreset);
        Assert.Equal(ProxyUsage.Never, same.ProxyUsage);
        Assert.Equal([1, 3], same.LinkedAudioVideoTracks);
        Assert.Equal(@"D:\Dữ liệu | /mnt/Dữ liệu", same.PathMappings);
    }
}
