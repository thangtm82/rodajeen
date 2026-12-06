namespace Rodaje.Media;

/// <summary>RodajeEN's per-user storage. Never discovers or migrates another installation's data.</summary>
public static class RuntimeDataPaths
{
    public const string ProductDirectoryName = "RodajeEN";

    /// <summary>A caller can explicitly opt into an alternate data root, for example for a portable preview.</summary>
    public static string Root
    {
        get
        {
            if (EnvironmentVariables.Read(EnvironmentVariables.Datos) is { } custom)
            {
                return Path.GetFullPath(custom);
            }

            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
            if (string.IsNullOrEmpty(local))
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile, Environment.SpecialFolderOption.DoNotVerify);
                local = !string.IsNullOrEmpty(home)
                    ? (OperatingSystem.IsWindows() ? Path.Combine(home, "AppData", "Local") : Path.Combine(home, ".local", "share"))
                    : throw new InvalidOperationException("No per-user data directory is available. Set RODAJE_DATOS.");
            }

            return Path.Combine(local, ProductDirectoryName);
        }
    }

    /// <summary>A cache-specific override wins. Otherwise the cache follows the app's effective data root.</summary>
    public static string CacheDirectory(string overrideVariable, string subdirectory) =>
        EnvironmentVariables.Read(overrideVariable) is { } custom ? Path.GetFullPath(custom) : Path.Combine(Root, subdirectory);
}
