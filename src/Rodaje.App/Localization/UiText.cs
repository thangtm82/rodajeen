using System.Globalization;
using System.Text;
using System.Text.Json;
using Rodaje.App.Services.Format;

namespace Rodaje.App.Localization;

// Session UI text is independent of the OS culture. JSON DOM loading is safe under Native AOT.
internal sealed class UiText
{
    private const string CatalogName = "Rodaje.App.i18n-probe.json";
    private readonly bool _pseudo;
    private static UiText? _current;

    private readonly Dictionary<string, string> _english;
    private readonly Dictionary<string, string> _active;

    internal UiText(string? requestedLanguage)
    {
        _pseudo = requestedLanguage == "qps-ploc";
        Language = IsKnown(requestedLanguage) ? requestedLanguage! : "en";
        using Stream stream = typeof(UiText).Assembly.GetManifestResourceStream(CatalogName)
            ?? throw new InvalidOperationException("Missing embedded catalog: " + CatalogName);
        using JsonDocument document = JsonDocument.Parse(stream);
        _english = ReadLocale(document.RootElement.GetProperty("en"));
        _active = Language == "en" ? _english : ReadLocale(document.RootElement.GetProperty(Language));
    }

    internal static UiText Current => _current ??= new UiText(null);

    internal static void Initialize(string? savedLanguage) => _current = new UiText(PreferenceLanguage(savedLanguage));

    // Only translated production locales can be selected. Vietnamese remains available in the AOT probe.
    internal static string PreferenceLanguage(string? tag) => tag == "es" ? "es" : "en";

    internal string Language { get; }

    internal NumberFormatInfo NumberFormat =>
        Language == "en" ? NumberFormatInfo.InvariantInfo : SpanishNumbers.Format;

    internal static bool IsKnown(string? tag) => tag is "en" or "es" or "vi";

    internal string Get(string key)
    {
        string value = _active.GetValueOrDefault(key) ?? _english[key];
        return _pseudo ? Pseudo(value) : value;
    }

    internal string GetOr(string key, string fallback) =>
        _active.ContainsKey(key) || _english.ContainsKey(key) ? Get(key) : fallback;

    internal string Format(string key, params object[] arguments) =>
        string.Format(CultureInfo.InvariantCulture, Get(key), arguments);

    internal string Raw(string key) => _active[key];

    internal IEnumerable<string> Keys => _active.Keys;

    private static string Pseudo(string value)
    {
        var text = new StringBuilder(value.Length + 12).Append('[');
        int depth = 0;
        foreach (char c in value)
        {
            if (c == '{')
            {
                depth++;
            }

            text.Append(depth == 0 ? c switch { 'a' => 'á', 'e' => 'ë', 'i' => 'ï', 'o' => 'ö', 'u' => 'ü', _ => c } : c);
            if (c == '}')
            {
                depth--;
            }
        }

        return text.Append(' ', Math.Max(4, value.Length / 3)).Append(']').ToString();
    }

    internal string ClipCount(int count) =>
        string.Format(CultureInfo.InvariantCulture, Get("message"), count);

    private static Dictionary<string, string> ReadLocale(JsonElement locale) =>
        locale.EnumerateObject().ToDictionary(
            entry => entry.Name,
            entry => entry.Value.GetString() ?? throw new InvalidDataException("Null probe string: " + entry.Name),
            StringComparer.Ordinal);
}
