namespace Rodaje.Media.Export;

/// <summary>Motivos estables para mostrar una decisión de copia directa, sin analizar el diagnóstico original.</summary>
public enum StreamCopyReason
{
    Copied,
    NoVideo,
    Disabled,
    OutputRate,
    NotSingleSource,
    StillImage,
    CannotReadMedia,
    ClipNoVideo,
    OffFrame,
    CannotReadKeyframes,
    Interlaced,
    BitrateOrSize,
    EncoderOverrides,
    CropOrAlpha,
    NoClip,
    MultipleLayers,
    TrackEffects,
    Transitions,
    GeneratedOrCompound,
    SpeedChange,
    ClipEffects,
    DiscontinuousSource,
    Gaps,
    MissingFile,
    Codec,
    Geometry,
    SourceRate,
    PixelFormat,
    Color,
    StartNotKeyframe,
    EndNotKeyframe,
    HdrToSdr,
    OpenStartGop,
    OpenEndGop,
}

/// <summary>Motivo y valores sin traducir; los identificadores, marcos y nombres proceden del plan original.</summary>
public sealed record StreamCopyDisplay(StreamCopyReason Reason, IReadOnlyList<object?> Arguments);
