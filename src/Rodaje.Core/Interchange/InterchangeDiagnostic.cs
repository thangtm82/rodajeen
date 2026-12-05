namespace Rodaje.Core.Interchange;

/// <summary>Stable reasons for localizing a report without parsing the original diagnostic.</summary>
public enum InterchangeDiagnosticCode
{
    Unknown,
    OtioNotATrack,
    OtioProjectMetadataDamaged,
    OtioThirdPartyMetadataIgnored,
    OtioUnknownItemGap,
    OtioGeneratorTitle,
    OtioNetworkOrUnsupportedMedia,
    OtioUnknownMediaReference,
    OtioClipMetadataDamaged,
    OtioClipEditedOutside,
    OtioInvalidTimecode,
    OtioAverageSpeed,
    OtioNormalizedFrameRate,
    OtioTickRounding,
    CompoundFirstAudioTrack,
    CompoundTransitionsLost,
    CompoundPartlyCoveredRetimeLost,
    ClipBeyondMedia,
    ClipTrimmedToMedia,
    OverlappingClipMoved,
    UnreadableMediaProbe,
    IncompatibleMediaProbe,
}

/// <summary>A reason and its literal display arguments, independent of the UI language.</summary>
public readonly record struct InterchangeDiagnostic(InterchangeDiagnosticCode Code, string? Value = null, string? SecondValue = null);
