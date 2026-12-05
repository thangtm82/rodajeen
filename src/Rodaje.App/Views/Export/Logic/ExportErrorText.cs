using Rodaje.Media.Export;

namespace Rodaje.App.Views.Export;

/// <summary>Qué puede hacer el usuario ante un error de exportación (el botón del aviso).</summary>
public enum ExportErrorAction
{
    None,

    /// <summary>Repetir con los mismos ajustes.</summary>
    Retry,

    /// <summary>Repetir sin el contenido que falta (LUT, transición o paquete).</summary>
    ContinueWithout,

    /// <summary>Volver al diálogo para elegir otra carpeta o nombre.</summary>
    ChooseOutput,

    /// <summary>Volver al diálogo para elegir otro formato o codificador.</summary>
    ChangeSettings,

    /// <summary>Abrir el gestor de complementos (contenido que falta).</summary>
    OpenPlugins,
}

/// <summary>Un error explicado: título, qué pasó, qué hacer y el botón.</summary>
public sealed record ExportErrorView(string Title, string Message, ExportErrorAction Action, string? ActionText);

/// <summary>Textos en español por <see cref="ExportErrorCode"/>; el mensaje del trabajo se añade si aporta.</summary>
public static class ExportErrorText
{
    /// <summary>Así empieza <see cref="ExportException.Culprit"/> cuando falta la fuente de un título.</summary>
    private const string FontCulprit = "fuente «";

    public static ExportErrorView For(ExportException error)
    {
        ArgumentNullException.ThrowIfNull(error);
        string culprit = error.Culprit is { Length: > 0 } c ? $" ({CulpritName(c)})" : "";
        string frame = error.Frame is { } f ? $" en el fotograma {f}" : "";
        string mediaFrame = error.MediaFrame is { } m ? $"el fotograma {m}" : "un fotograma";
        string medium = error.Culprit is { Length: > 0 } named ? $"«{CulpritName(named)}»" : "un medio";
        string exported = error.Frame is { } e ? $" (fotograma {e} de la exportación)" : "";
        (string title, string message) = error.Code switch
        {
            ExportErrorCode.MediaMissing => ("Falta un medio", $"Un video o audio de la secuencia no se encuentra o no se puede abrir{culprit}. Vuelve a enlazarlo o quítalo y exporta otra vez."),
            ExportErrorCode.DecodeFailed => ("No se pudo leer un fotograma", $"No se pudo decodificar {mediaFrame} de {medium}{exported}. Puede estar dañado o usar un formato que este equipo no decodifica: prueba a generar su proxy o a convertirlo, y exporta de nuevo."),
            ExportErrorCode.ContentMissing => ("Falta contenido", $"La secuencia usa una LUT, transición o paquete que no está instalado{culprit}. Puedes instalarlo o exportar sin él."),
            ExportErrorCode.EffectFailed => ("Un efecto falló", $"Un efecto no se pudo aplicar{culprit}{frame}. Puedes exportar sin él o quitarlo del clip."),
            ExportErrorCode.GpuFailed => ("La tarjeta gráfica se quedó sin memoria", "Cierra otros programas que usen la GPU o elige «Bajo rendimiento» y vuelve a intentarlo."),
            ExportErrorCode.EncoderMissing => ("Falta el codificador", $"Este equipo no tiene el codificador que pide el formato{culprit}. Sin GPU compatible ni Media Foundation (Windows N o Windows Server) no hay H.264 ni HEVC: elige AV1 o VP9. Si falla con todos, reinstala Rodaje."),
            ExportErrorCode.EncoderRejected => ("El codificador no aceptó los ajustes", "Elige otro codificador (por ejemplo, el de CPU) o vuelve a un preajuste."),
            ExportErrorCode.EncoderFailed => ("El codificador se detuvo", "Prueba otra vez; si se repite, elige otro codificador en Avanzado."),
            ExportErrorCode.DiskFull => ("No hay espacio en el disco", "Libera espacio o guarda en otro disco."),
            // El motivo cambia mucho (carpeta con archivos, exportación cancelada que aún se cierra, temporal sin renombrar): se dice el real.
            ExportErrorCode.OutputNotWritable => ("No se puede escribir ahí", $"{Reason(error)}Si no se resuelve, elige otra carpeta u otro nombre."),
            // El motivo lo da el plan en español («Entrelazado, el alto tiene que ser par…»); sin él solo quedaba la pista.
            ExportErrorCode.InvalidSettings => ("Los ajustes no son válidos", $"{Reason(error)}Revisa el formato en Avanzado o vuelve a un preajuste."),
            ExportErrorCode.Canceled => ("Exportación cancelada", "No se guardó ningún archivo."),
            _ => ("La exportación falló", "Algo inesperado la detuvo. Vuelve a intentarlo; los detalles quedan en rodaje-error.txt."),
        };

        if (IsMissingFont(error))
        {
            (title, message) = ("Falta una fuente", $"Un título usa la {error.Culprit}, que no está instalada. Instala su paquete o exporta con la fuente de respaldo.");
        }

        ExportErrorAction action = ActionFor(error);
        return new(title, message, action, ActionText(action));
    }

    internal static ExportErrorAction ActionFor(ExportException error) => error.Code switch
    {
        ExportErrorCode.ContentMissing when !error.CanContinueWithout => ExportErrorAction.OpenPlugins,
        ExportErrorCode.ContentMissing or ExportErrorCode.EffectFailed => ExportErrorAction.ContinueWithout,
        ExportErrorCode.DiskFull or ExportErrorCode.OutputNotWritable => ExportErrorAction.ChooseOutput,
        ExportErrorCode.EncoderMissing or ExportErrorCode.EncoderRejected or ExportErrorCode.InvalidSettings => ExportErrorAction.ChangeSettings,
        ExportErrorCode.Canceled => ExportErrorAction.None,
        _ => ExportErrorAction.Retry,
    };

    internal static bool IsMissingFont(ExportException error) =>
        error.Code == ExportErrorCode.ContentMissing
        && (error.MissingFontFamily is { Length: > 0 } || error.Culprit?.StartsWith(FontCulprit, StringComparison.Ordinal) == true);

    internal static string? MissingFontFamily(ExportException error)
    {
        if (!IsMissingFont(error))
        {
            return null;
        }

        if (error.MissingFontFamily is { Length: > 0 } family)
        {
            return family;
        }

        string? legacy = error.Culprit;
        return legacy is not null && legacy.EndsWith('»') ? legacy[FontCulprit.Length..^1] : legacy;
    }

    /// <summary>El mensaje de la excepción como frase terminada en punto y un espacio, o nada si no trae.</summary>
    private static string Reason(ExportException error)
    {
        string text = error.Message.Trim();
        return text.Length == 0 ? "" : text.EndsWith('.') ? text + " " : text + ". ";
    }

    /// <summary>El nombre del archivo de una ruta, o la referencia de paquete tal cual.</summary>
    internal static string CulpritName(string culprit) =>
        Path.GetFileName(culprit.TrimEnd('\\', '/')) is { Length: > 0 } name ? name : culprit;

    public static string? ActionText(ExportErrorAction action) => action switch
    {
        ExportErrorAction.Retry => "Reintentar",
        ExportErrorAction.ContinueWithout => "Exportar sin él",
        ExportErrorAction.ChooseOutput => "Elegir otra carpeta",
        ExportErrorAction.ChangeSettings => "Cambiar ajustes",
        ExportErrorAction.OpenPlugins => "Complementos",
        _ => null,
    };
}
