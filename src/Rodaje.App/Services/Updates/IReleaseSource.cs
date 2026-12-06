namespace Rodaje.App.Services.Updates;

/// <summary>
/// De dónde sale la última versión publicada: el JSON de la release más reciente del repositorio. Lo real es
/// una fuente inyectada; RodajeEN no conecta el comprobador a ningún servicio. Una fuente puede fallar:
/// <see cref="UpdateChecker"/> lo trata como «no se pudo comprobar».
/// </summary>
public interface IReleaseSource
{
    /// <summary>El cuerpo JSON de la última release, tal como lo devuelve la API.</summary>
    Task<string> GetLatestReleaseJsonAsync(CancellationToken cancellationToken);
}
