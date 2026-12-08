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

    internal string DisplayName(PluginEntry entry) => Name(entry.Catalog, entry.Id, entry.Kind, entry.Name);

    internal string DisplayDescription(PluginEntry entry) =>
        entry.Catalog?.Description == entry.Description
            ? CardText(entry.Catalog, entry.Id, entry.Kind, "Description", entry.Description)
            : entry.Description;

    internal string InstalledName(PackageManifest manifest, PackageCatalog catalog) =>
        Name(catalog.Find(manifest.Id), manifest.Id, manifest.Kind, manifest.Name);

    private string Name(CatalogEntry? entry, string id, PackageKind kind, string name)
    {
        // Two stock manifests use shorter names than their bundled catalog cards.
        bool stockName = name == entry?.Name || (text.Language != "es"
            && ((id, name) is ("rodaje-camaras", "Cámaras") or ("rodaje-sonidos", "Sonidos")));
        return stockName ? CardText(entry, id, kind, "Name", name) : name;
    }

    // Localize the stock labels, not package manifests or names chosen by a third-party author.
    private string CardText(CatalogEntry? catalog, string id, PackageKind kind, string field, string value)
    {
        if (catalog is null || catalog.Kind != kind || catalog.Id != id
            || !string.Equals(catalog.Repository.AbsoluteUri, "https://github.com/Dathinel/" + id, StringComparison.OrdinalIgnoreCase))
        {
            return value;
        }

        string prefix = kind == PackageKind.Module ? "Modules.Catalog." : "Plugins.Packs.";
        return text.GetOr(prefix + id + "." + field, value);
    }

    internal string LibraryState(PluginEntry entry) => entry.IsInstalled
        ? Format("Installed", entry.InstalledVersion!) : Get("NotInstalled");

    internal string State(PluginEntry entry, long missingModelBytes) => entry.Installed switch
    {
        null => Get("NotInstalled"),
        { Origin: PackageOrigin.Bundled } installed => Format("Bundled", installed.Manifest.Version),
        { } installed when missingModelBytes > 0 => Format("NeedsModels", installed.Manifest.Version, Size(missingModelBytes)),
        { } installed => Format("Installed", installed.Manifest.Version),
    };

    internal string WorksIn(PluginEntry entry)
    {
        IReadOnlyList<string>? appIds = entry.Installed?.Manifest.Apps ?? entry.Catalog?.Apps;
        if (appIds is null || appIds.Count != entry.WorksIn.Count)
        {
            return Format("WorksIn", string.Join(", ", entry.WorksIn));
        }

        return Format("WorksIn", string.Join(", ", appIds.Select((id, i) =>
            text.GetOr("Plugins.Apps." + id, entry.WorksIn[i]))));
    }

    internal string TechnicalDetails(string diagnostic) => Format("TechnicalDetails", diagnostic);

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
