using Rodaje.App.Localization;
using Rodaje.Packages;

namespace Rodaje.App.Services.MotionTemplates;

/// <summary>Only application chrome is localized. Template authors control labels, names and values.</summary>
internal static class TemplateInspectorText
{
    internal static string Get(UiText text, string key) => text.Get("Inspector.Template." + key);

    internal static string Format(UiText text, string key, params object[] arguments) =>
        text.Format("Inspector.Template." + key, arguments);

    internal static string Source(UiText text, string? source) =>
        source is { } raw && PackageReference.TryParse(raw, out PackageReference? reference)
            ? Format(text, "Source.Package", reference.PackageId, reference.Version)
            : Get(text, "Source.Own");

    internal static string UpdateAction(UiText text, string reference) =>
        PackageReference.TryParse(reference, out PackageReference? parsed)
            ? Format(text, "Update.ToVersion", parsed.Version)
            : Get(text, "Update.Action");

    internal static (string Title, string Message) Updated(UiText text, string reference, IReadOnlyList<string> discardedLabels)
    {
        string title = PackageReference.TryParse(reference, out PackageReference? parsed)
            ? Format(text, "Update.DoneVersion", parsed.Version)
            : Get(text, "Update.Done");
        string message = discardedLabels.Count == 0
            ? Get(text, "Update.Kept")
            : Format(text, "Update.Discarded", string.Join(", ", discardedLabels));
        return (title, message);
    }
}
