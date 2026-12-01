using Rodaje.App.Localization;
using Rodaje.App.Services.Media;

namespace Rodaje.App.Shell;

/// <summary>Diálogos de abrir y guardar archivos; cada sistema los muestra en su archivo (<c>FileDialogs.Windows.cs</c>, <c>FileDialogs.Desktop.cs</c>).</summary>
internal static partial class FileDialogs
{
    public static (string Name, string Spec) ProjectFilter => (UiText.Current.Get("Shell.Filter.Project"), "*.rodaje");

    private static readonly string MediaSpec = string.Join(';', WatchedFolderScanner.MediaExtensions.Select(e => "*" + e));

    public static (string Name, string Spec) MediaFilter =>
        (UiText.Current.Get("Shell.Filter.Media"), MediaSpec);

    public static (string Name, string Spec) AllFilter => (UiText.Current.Get("Shell.Filter.All"), "*.*");

    /// <summary>En el modo caos, responde en lugar del diálogo de abrir (título, varios, filtros): no se abre ninguna ventana.</summary>
    public static Func<string, bool, (string Name, string Spec)[], IReadOnlyList<string>>? FakeOpen { get; set; }

    /// <summary>En el modo caos, responde en lugar del diálogo de guardar (título, nombre sugerido, extensión).</summary>
    public static Func<string, string, string, string?>? FakeSave { get; set; }
}