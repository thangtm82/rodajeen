using System.Diagnostics;
using System.Net;
using Dathinel.Sala;
using Rodaje.App.Services.Format;
using Rodaje.App.Services.Settings;

namespace Rodaje.App.Services.Collab;

/// <summary>
/// Lo que Preferencias › Colaboración decide sobre la sala: el relé (públicos de n0 o uno propio, con su
/// comprobación), el nombre por defecto y la carpeta por defecto de las copias. La red se lee de los
/// ajustes cada vez que se abre o se entra en una sala, para que cambiarla no exija reiniciar.
/// </summary>
public static class CollabNetwork
{
    /// <summary>La petición de «Probar conexión»: un GET de {relé}/ping, que los relés de iroh sirven para medir distancia.</summary>
    public const string ProbePath = "ping";

    /// <summary>Lo máximo que tarda la comprobación entera (conectar, TLS y cabeceras).</summary>
    public static TimeSpan ProbeTimeout { get; } = TimeSpan.FromSeconds(8);

    /// <summary>
    /// La red con la que se abre o se entra en una sala según los ajustes: «n0» por defecto, o la
    /// dirección del relé propio si está puesta. <see cref="Red.SoloRele"/> sale de la casilla
    /// «Solo por relé» de Preferencias.
    /// </summary>
    /// <exception cref="CollabException">La dirección del relé propio guardada no vale.</exception>
    public static Red ForSettings(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.CollabRelayUrl is { Length: > 0 } raw)
        {
            if (TryNormalizeRelayUrl(raw, out string? url, out string? problem) && url is not null)
            {
                return new Red(url, settings.CollabRelayOnly);
            }

            throw new CollabException("La dirección del relé propio guardada en Preferencias › Colaboración no vale: " + problem);
        }

        return new Red("n0", settings.CollabRelayOnly);
    }

    /// <summary>
    /// Dice si una dirección de relé vale — «https://» con un servidor válido, sin usuario ni
    /// contraseña y sin ruta, «?» ni «#» — y la deja en su forma corta (host en minúsculas,
    /// «/» al final) para dársela a <see cref="Red"/>.
    /// </summary>
    public static bool TryNormalizeRelayUrl(string? raw, out string? url, out string? problem)
    {
        bool valid = TryNormalizeRelayAddress(raw, out url, out RelayAddressIssue? issue);
        problem = issue switch
        {
            RelayAddressIssue.Missing => "Escribe la dirección del relé (empieza por «https://»).",
            RelayAddressIssue.HttpsRequired => "La dirección del relé tiene que empezar por «https://».",
            RelayAddressIssue.InvalidUri => "Esa dirección no se puede leer como una dirección web.",
            RelayAddressIssue.Credentials => "La dirección del relé no puede llevar usuario ni contraseña.",
            RelayAddressIssue.Host => "El servidor de esa dirección no es un nombre ni una IP válidos.",
            RelayAddressIssue.ExtraParts => "La dirección del relé es solo el servidor (y si hace falta el puerto): sin ruta, sin «?» y sin «#».",
            _ => null,
        };
        return valid;
    }

    internal static bool TryNormalizeRelayAddress(string? raw, out string? url, out RelayAddressIssue? problem)
    {
        url = null;
        problem = null;
        string text = raw?.Trim() ?? "";
        if (text.Length == 0)
        {
            problem = RelayAddressIssue.Missing;
            return false;
        }

        if (!text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            problem = RelayAddressIssue.HttpsRequired;
            return false;
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out Uri? uri))
        {
            problem = RelayAddressIssue.InvalidUri;
            return false;
        }

        if (uri.UserInfo.Length > 0)
        {
            problem = RelayAddressIssue.Credentials;
            return false;
        }

        if (uri.Host.Length == 0 || uri.HostNameType == UriHostNameType.Unknown)
        {
            problem = RelayAddressIssue.Host;
            return false;
        }

        if (uri.LocalPath is not ("" or "/") || uri.Query.Length > 0 || uri.Fragment.Length > 0)
        {
            problem = RelayAddressIssue.ExtraParts;
            return false;
        }

        url = uri.AbsoluteUri;
        return true;
    }

    /// <summary>
    /// «Probar conexión»: un GET corto de {relé}/ping sin mandar nada del usuario. Dice si un relé
    /// de iroh contestó; se puede cancelar y, con todo, espera como mucho <see cref="ProbeTimeout"/>.
    /// </summary>
    public static async Task<RelayProbeResult> ProbeAsync(Uri relay, CancellationToken cancellationToken)
    {
        RelayProbeOutcome outcome = await ProbeOutcomeAsync(relay, cancellationToken).ConfigureAwait(false);
        return outcome.Kind switch
        {
            RelayProbeKind.Responded => new RelayProbeResult(true, string.Create(SpanishNumbers.Format, $"El relé responde (en {outcome.Seconds:0.0} s).")),
            RelayProbeKind.UnexpectedStatus => new RelayProbeResult(false, $"El servidor contesta (HTTP {outcome.Status}), pero no como un relé de iroh. Comprueba la dirección."),
            RelayProbeKind.Timeout => new RelayProbeResult(false, string.Create(SpanishNumbers.Format, $"No respondió en {outcome.Seconds:0} segundos. Comprueba que el relé está encendido y que la dirección es la buena.")),
            _ => new RelayProbeResult(false, "No se pudo conectar con el relé: " + outcome.Detail),
        };
    }

    internal static async Task<RelayProbeOutcome> ProbeOutcomeAsync(Uri relay, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(relay);
        using var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.None,
            ConnectTimeout = TimeSpan.FromSeconds(5),
        };
        using var http = new HttpClient(handler) { Timeout = ProbeTimeout };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Rodaje/" + CollabHost.CurrentVersion());
        long start = Stopwatch.GetTimestamp();
        try
        {
            using HttpResponseMessage response = await http.GetAsync(new Uri(relay, ProbePath), HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            return response.IsSuccessStatusCode
                ? new RelayProbeOutcome(RelayProbeKind.Responded, Seconds: Stopwatch.GetElapsedTime(start).TotalSeconds)
                : new RelayProbeOutcome(RelayProbeKind.UnexpectedStatus, Status: (int)response.StatusCode);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return ex is TaskCanceledException
                ? new RelayProbeOutcome(RelayProbeKind.Timeout, Seconds: ProbeTimeout.TotalSeconds)
                : new RelayProbeOutcome(RelayProbeKind.ConnectionFailed, Detail: ex.Message);
        }
    }

    /// <summary>
    /// A rooted preference wins. A portable or sandboxed session keeps default room copies under its own root;
    /// otherwise use the product's Documents folder when the platform provides one.
    /// </summary>
    public static string DefaultRoomsFolder(AppSettings? settings)
    {
        if (settings?.CollabRoomsFolder is { Length: > 0 } folder && Path.IsPathRooted(folder))
        {
            return folder;
        }

        if (AppDataPaths.Sandbox is { } sandbox)
        {
            return Path.Combine(sandbox, "Salas");
        }

        if (Rodaje.Media.EnvironmentVariables.Read(AppDataPaths.OverrideVariable) is not null)
        {
            return Path.Combine(AppDataPaths.Root, "Salas");
        }

        string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments, Environment.SpecialFolderOption.DoNotVerify);
        return string.IsNullOrEmpty(documents)
            ? Path.Combine(AppDataPaths.Root, "Salas")
            : Path.Combine(documents, Rodaje.Media.RuntimeDataPaths.ProductDirectoryName, "Salas");
    }
}

/// <summary>Lo que contesta «Probar conexión»: si un relé de iroh respondió y el texto para mostrar.</summary>
public sealed record RelayProbeResult(bool Ok, string Text);

internal enum RelayAddressIssue { Missing, HttpsRequired, InvalidUri, Credentials, Host, ExtraParts }

internal enum RelayProbeKind { Responded, UnexpectedStatus, Timeout, ConnectionFailed }

internal readonly record struct RelayProbeOutcome(RelayProbeKind Kind, double Seconds = 0, int Status = 0, string? Detail = null);
