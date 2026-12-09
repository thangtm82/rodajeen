namespace Rodaje.App.Services.Settings;

public sealed partial class AppSettings
{
    public AiMediaProviderProfile[]? AiMediaProfiles { get; set; }

    internal AiMediaProviderProfile[] MediaProfiles => AiMediaProfiles ?? (
        AiMediaCustomUrl is { Length: > 0 } legacy
            ? [new("custom", "", "custom", legacy, legacy, AiMediaCustomImageModels, AiMediaCustomVideoModels)]
            : []);

    public string? AiMediaPreferredProvider { get; set; }
    public string? AiMediaCustomUrl { get; set; }
    public string? AiMediaCustomImageModels { get; set; }
    public string? AiMediaCustomVideoModels { get; set; }
    public string? AiMediaFalImageModels { get; set; }
    public string? AiMediaFalVideoModels { get; set; }
}

public sealed record AiMediaProviderProfile(string Id, string Name, string Type, string? ImageUrl, string? VideoUrl,
    string? ImageModels, string? VideoModels)
{
    public string? Url(bool video) => video ? VideoUrl : ImageUrl;
    public string? Models(bool video) => video ? VideoModels : ImageModels;
}
