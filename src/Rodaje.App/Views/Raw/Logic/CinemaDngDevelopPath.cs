namespace Rodaje.App.Views.Raw;

internal enum CinemaDngDevelopPath
{
    Cpu,
    Gpu,
    PendingFrame,
}

/// <summary>Camino de revelado y opciones que siguen siendo útiles antes de leer el primer cuadro.</summary>
internal sealed record CinemaDngDevelopChoice(CinemaDngDevelopPath Path, bool OfferQuality)
{
    public static CinemaDngDevelopChoice Decide(bool hasHardwareGpu, bool moduleOffersMosaic, bool? isBayer)
    {
        CinemaDngDevelopPath path = !hasHardwareGpu || !moduleOffersMosaic || isBayer == false
            ? CinemaDngDevelopPath.Cpu
            : isBayer is null ? CinemaDngDevelopPath.PendingFrame : CinemaDngDevelopPath.Gpu;
        return new(path, path != CinemaDngDevelopPath.Gpu);
    }
}
