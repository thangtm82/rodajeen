using System.Globalization;
using System.Text.Json;
using Rodaje.App.Services.Format;

namespace Rodaje.App.Localization;

// Only the opt-in spike reads this catalog. No OS culture or runtime serialization metadata is required.
internal sealed class ProbeText
{
    private const string CatalogName = "Rodaje.App.i18n-probe.json";
    private readonly Dictionary<string, string> _english;
    private readonly Dictionary<string, string> _active;

    internal ProbeText(string? requestedLanguage)
    {
        Language = IsSupported(requestedLanguage) ? requestedLanguage! : "en";
        using Stream stream = typeof(ProbeText).Assembly.GetManifestResourceStream(CatalogName)
            ?? throw new InvalidOperationException("Missing embedded catalog: " + CatalogName);
        using JsonDocument document = JsonDocument.Parse(stream);
        _english = ReadLocale(document.RootElement.GetProperty("en"));
        _active = Language == "en" ? _english : ReadLocale(document.RootElement.GetProperty(Language));
    }

    internal string Language { get; }

    internal NumberFormatInfo NumberFormat =>
        Language == "en" ? NumberFormatInfo.InvariantInfo : SpanishNumbers.Format;

    internal static bool IsSupported(string? tag) => tag is "en" or "es" or "vi";

    internal string Get(string key) =>
        _active.TryGetValue(key, out string? value) ? value : _english[key];

    internal string ClipCount(int count) =>
        string.Format(CultureInfo.InvariantCulture, Get("message"), count);

    private static Dictionary<string, string> ReadLocale(JsonElement locale) =>
        locale.EnumerateObject().ToDictionary(
            entry => entry.Name,
            entry => entry.Value.GetString() ?? throw new InvalidDataException("Null probe string: " + entry.Name),
            StringComparer.Ordinal);
}
