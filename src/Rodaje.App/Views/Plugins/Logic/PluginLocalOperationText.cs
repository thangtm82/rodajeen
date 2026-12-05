using Rodaje.App.Localization;
using Rodaje.Packages;

namespace Rodaje.App.Views.Plugins.Logic;

/// <summary>Local install/removal captions; filenames, manifest values and technical details are data.</summary>
internal sealed class PluginLocalOperationText(UiText text)
{
    internal static PluginLocalOperationText Current => new(UiText.Current);

    internal string Get(string key) => text.Get("Plugins.Local." + key);

    internal string Format(string key, params object[] args) => text.Format("Plugins.Local." + key, args);

    internal (string Name, string Spec) PackageFilter => (Get("PackageFilter"), "*" + PackageManifest.FileExtension);

    internal string InstallDetails(InstallResult result)
    {
        PackageManifest manifest = result.Package.Manifest;
        string summary = result.Outcome switch
        {
            InstallOutcome.Updated => Format("Updated", result.PreviousVersion!, manifest.Version),
            InstallOutcome.Reinstalled => Format("Reinstalled", manifest.Version),
            InstallOutcome.Downgraded => Format("Downgraded", manifest.Version),
            _ => Format("VersionAndContents", manifest.Version, new PluginCatalogText(text).Contents(manifest)),
        };
        return result.Warnings.Count == 0 ? summary : summary + "\n" + string.Join("\n", result.Warnings);
    }
}
