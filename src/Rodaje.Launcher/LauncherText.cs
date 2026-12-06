using System.Globalization;

namespace Rodaje.Launcher;

/// <summary>The launcher runs before the editor can load its language preference.</summary>
internal static class LauncherText
{
    internal const string Product = "RodajeEN";

    // Windows LANGID: the low ten bits are the primary language, independent of region.
    internal static bool IsSpanish(ushort languageId) => (languageId & 0x03ff) == 0x0a;

    internal static string MissingEditor(string path, ushort languageId) => IsSpanish(languageId)
        ? $"No se encuentra {path}.\n\nVuelve a extraer el archivo completo de RodajeEN. La carpeta «app» debe estar junto a este Rodaje.exe (puede estar oculta)."
        : $"Could not find {path}.\n\nExtract the entire RodajeEN archive again. The app folder must be next to this Rodaje.exe (it may be hidden).";

    internal static string LaunchFailed(string path, int win32Error, ushort languageId)
    {
        string code = win32Error.ToString(CultureInfo.InvariantCulture);
        return IsSpanish(languageId)
            ? $"No se pudo abrir {path} (error de Windows {code})."
            : $"Could not start {path} (Windows error {code}).";
    }
}
