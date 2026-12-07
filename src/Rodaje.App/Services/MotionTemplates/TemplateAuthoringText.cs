using Rodaje.App.Localization;

namespace Rodaje.App.Services.MotionTemplates;

internal static class TemplateAuthoringText
{
    internal static string Get(UiText text, string key) => text.Get("Timeline.TemplateAuthoring." + key);

    internal static string Format(UiText text, string key, params object[] args) =>
        text.Format("Timeline.TemplateAuthoring." + key, args);

    internal static string Field(UiText text, TemplateField field) => Get(text, "Field." + field);

    internal static string Layer(UiText text, int index, string title)
    {
        string excerpt = title.ReplaceLineEndings(" ");
        const int limit = 40;
        if (excerpt.Length > limit)
        {
            int end = char.IsHighSurrogate(excerpt[limit - 1]) && char.IsLowSurrogate(excerpt[limit]) ? limit - 1 : limit;
            excerpt = excerpt[..end] + "…";
        }

        return Format(text, "Layer", index + 1, excerpt);
    }
}
