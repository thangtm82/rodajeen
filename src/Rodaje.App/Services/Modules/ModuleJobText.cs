using Rodaje.App.Localization;

namespace Rodaje.App.Services.Modules;

internal static class ModuleJobText
{
    internal static string Get(UiText text, string key) => text.Get("ModuleJobs." + key);

    internal static string Format(UiText text, string key, params object[] args) => text.Format("ModuleJobs." + key, args);

    internal static string CancelName(UiText text, string title) => Format(text, "CancelName", title);

    internal static string Finished(UiText text, ModuleJob job) => job.State switch
    {
        ModuleJobState.Completed => Get(text, "Completed"),
        ModuleJobState.Cancelled => Get(text, "Cancelled"),
        _ => job.Error ?? Get(text, "Failed"),
    };
}
