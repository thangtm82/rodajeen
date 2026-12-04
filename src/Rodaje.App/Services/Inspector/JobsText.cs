using Rodaje.App.Localization;
using Rodaje.Media.Proxies;

namespace Rodaje.App.Services.Inspector;

internal static class JobsText
{
    private static readonly Lazy<UiText> LegacySpanish = new(() => new UiText("es"));

    internal static UiText Spanish => LegacySpanish.Value;

    internal static string Get(UiText text, string key) => text.Get("Inspector.Jobs." + key);

    internal static string Format(UiText text, string key, params object[] arguments) =>
        text.Format("Inspector.Jobs." + key, arguments);

    internal static string ProxySummary(UiText text, int active, bool canGenerate) => active switch
    {
        0 when !canGenerate => Get(text, "Proxy.UnavailableSummary"),
        0 => Get(text, "Proxy.NoneActive"),
        1 => Format(text, "Proxy.Active.One", active),
        _ => Format(text, "Proxy.Active.Many", active),
    };

    internal static string Generating(UiText text, ProxyStatus status)
    {
        double percent = Math.Round(status.Progress * 100);
        return status.Detail is { Speed: > 0 } detail
            ? Format(text, "Proxy.Generating.Speed", percent, detail.Speed.ToString("0.0", text.NumberFormat))
            : Format(text, "Proxy.Generating", percent);
    }
}
