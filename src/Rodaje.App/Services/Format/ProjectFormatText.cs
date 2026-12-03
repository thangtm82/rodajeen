using Rodaje.App.Localization;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;

namespace Rodaje.App.Services.Format;

// Display only: choices and selection still use AspectChoice, ClipFit, SequenceColorSpace and Rational.
internal static class ProjectFormatText
{
    internal static string Aspect(UiText text, int width, int height) =>
        ProjectFormats.AspectName(width, height, text.NumberFormat);

    internal static string FramesPerSecond(UiText text, Rational rate) =>
        rate.ToDouble().ToString("0.###", text.NumberFormat);

    internal static string AspectUse(UiText text, AspectChoice aspect) =>
        text.Get("ProjectFormat.Aspect." + (aspect.Custom ? "Custom" : aspect.Label));

    internal static string FitLabel(UiText text, ClipFit fit) =>
        text.Get("ProjectFormat.Fit." + ProjectFormats.Normalize(fit));

    internal static string FitHelp(UiText text, ClipFit fit) =>
        text.Get("ProjectFormat.Fit." + ProjectFormats.Normalize(fit) + ".Help");

    internal static string ColorHelp(UiText text, SequenceColorSpace space) =>
        text.Get("ProjectFormat.Color." + space);

    internal static string Describe(UiText text, Sequence sequence)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        string result = text.Format("ProjectFormat.Summary", Aspect(text, sequence.Width, sequence.Height),
            sequence.Width, sequence.Height, FramesPerSecond(text, sequence.FrameRate));
        return sequence.ColorSpace == SequenceColorSpace.Sdr709 ? result : result + " · " + ProjectFormats.ColorSpaceName(sequence.ColorSpace);
    }
}
