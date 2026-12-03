using System.Globalization;
using Rodaje.App.Localization;
using Rodaje.App.Services.Format;
using Rodaje.Core.Model;
using Rodaje.Engine.Presentation;

namespace Rodaje.App.Services.Inspector;

/// <summary>Lo que muestra el panel Propiedades sin nada seleccionado: el formato y el contenido de la secuencia abierta.</summary>
internal static class SequenceSummary
{
    internal static IReadOnlyList<(string Label, string Value)> Describe(Sequence sequence, UiText text)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        int clips = sequence.AllTracks.Sum(t => t.Clips.Count);
        return
        [
            (text.Get("Inspector.Sequence.Aspect"), ProjectFormatText.Aspect(text, sequence.Width, sequence.Height)),
            (text.Get("ProjectFormat.Resolution"), string.Create(CultureInfo.InvariantCulture, $"{sequence.Width}×{sequence.Height}")),
            (text.Get("ProjectFormat.FrameRate"), ProjectFormatText.FramesPerSecond(text, sequence.FrameRate)),
            (text.Get("Inspector.Sequence.Duration"), Timecode.Format(sequence.Duration)),
            (text.Get("Inspector.Sequence.Clips"), clips.ToString(CultureInfo.InvariantCulture)),
            (text.Get("Inspector.Sequence.Tracks"), text.Format("Inspector.Sequence.TrackCounts", sequence.VideoTracks.Count, sequence.AudioTracks.Count)),
        ];
    }
}
