using Rodaje.App.Localization;

namespace Rodaje.App.Services.Templates;

internal static class ProjectTemplateText
{
    internal static string? FactoryKey(ProjectTemplate template) => template.Id switch
    {
        BuiltInTemplates.Landscape1080Id => "Shell.Template.Factory.Landscape1080",
        BuiltInTemplates.Vertical1080Id => "Shell.Template.Factory.Vertical1080",
        BuiltInTemplates.Square1080Id => "Shell.Template.Factory.Square1080",
        BuiltInTemplates.Portrait1080Id => "Shell.Template.Factory.Portrait1080",
        BuiltInTemplates.Landscape4KId => "Shell.Template.Factory.Landscape4K",
        _ => null,
    };

    internal static string Name(UiText text, ProjectTemplate template) =>
        FactoryKey(template) is { } key ? text.Get(key) : template.Name;

    internal static string Summary(UiText text, ProjectTemplate template) =>
        text.Format("Shell.Template.Summary", template.Width, template.Height, ProjectTemplate.FormatRate(template.FrameRate),
            template.VideoTracks.Count, template.AudioTracks.Count);
}
