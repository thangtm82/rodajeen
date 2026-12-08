using Rodaje.App.Localization;
using Rodaje.App.Services.Packages;
using Rodaje.Packages;

namespace Rodaje.App.Views.Plugins.Logic;

/// <summary>Display text only. Catalog entries, manifest fields and installer decisions are not modified.</summary>
internal sealed class PluginCatalogText(UiText text)
{
    internal static PluginCatalogText Current => new(UiText.Current);

    internal string Get(string key) => text.Get("Plugins.Catalog." + key);

    internal string Format(string key, params object[] args) => text.Format("Plugins.Catalog." + key, args);

    internal string DisplayName(PluginEntry entry) => IsKnownModule(entry) && entry.Name == entry.Catalog!.Name
        ? text.GetOr("Modules.Catalog." + entry.Id + ".Name", entry.Name) : entry.Name;

    internal string DisplayDescription(PluginEntry entry) => IsKnownModule(entry) && entry.Description == entry.Catalog!.Description
        ? text.GetOr("Modules.Catalog." + entry.Id + ".Description", entry.Description) : entry.Description;

    // Translate the fork's known module cards only; local/third-party metadata remains verbatim.
    private static bool IsKnownModule(PluginEntry entry) =>
        entry.Kind == PackageKind.Module && entry.Catalog is { Kind: PackageKind.Module } catalog
        && catalog.Id == entry.Id && string.Equals(catalog.Repository.AbsoluteUri,
            "https://github.com/Dathinel/" + entry.Id, StringComparison.OrdinalIgnoreCase);

    internal string LibraryState(PluginEntry entry) => entry.IsInstalled
        ? Format("Installed", entry.InstalledVersion!) : Get("NotInstalled");

    internal string State(PluginEntry entry, long missingModelBytes) => entry.Installed switch
    {
        null => Get("NotInstalled"),
        { Origin: PackageOrigin.Bundled } installed => Format("Bundled", installed.Manifest.Version),
        { } installed when missingModelBytes > 0 => Format("NeedsModels", installed.Manifest.Version, Size(missingModelBytes)),
        { } installed => Format("Installed", installed.Manifest.Version),
    };

    internal string WorksIn(PluginEntry entry) => Format("WorksIn", string.Join(", ", entry.WorksIn));

    internal string Contents(PackageManifest manifest) => manifest.Kind == PackageKind.Module ? Get("AiModule")
        : Format(manifest.Items.Count == 1 ? "OneItem" : "ManyItems", manifest.Items.Count);

    internal string InstallLabel(bool hasUpdate, long missingModelBytes) =>
        Get(hasUpdate ? "Update" : missingModelBytes > 0 ? "DownloadModels" : "Install");

    internal string InstallTooltip(bool hasUpdate, long missingModelBytes, bool downloadsAvailable, string? diagnostic)
    {
        if (missingModelBytes > 0 && !hasUpdate)
        {
            return Get("ModelsHelp");
        }

        return downloadsAvailable ? Get(hasUpdate ? "UpdateHelp" : "InstallHelp")
            : WithDetails(Get("DownloadUnavailable"), diagnostic);
    }

    internal string DownloadNotice(bool downloadsAvailable, string? diagnostic) => downloadsAvailable
        ? WithDetails(Get("VerificationNote"), diagnostic, "RefreshFailed")
        : WithDetails(Get("LocalInstallNote"), diagnostic);

    private string WithDetails(string heading, string? diagnostic, string key = "WithDetails") =>
        string.IsNullOrWhiteSpace(diagnostic) ? heading : Format(key, heading, diagnostic);

    internal string Size(long bytes) => bytes >= 1L << 30
        ? (bytes / (double)(1L << 30)).ToString("0.0", text.NumberFormat) + " GB"
        : Math.Max(1, (long)Math.Round(bytes / (double)(1L << 20))).ToString(text.NumberFormat) + " MB";
}
