namespace Rodaje.App.Services.Settings;

public sealed partial class AppSettings
{
    public string? AiMediaPreferredProvider { get; set; }
    public string? AiMediaCustomUrl { get; set; }
    public string? AiMediaCustomImageModels { get; set; }
    public string? AiMediaCustomVideoModels { get; set; }
    public string? AiMediaFalImageModels { get; set; }
    public string? AiMediaFalVideoModels { get; set; }
}
