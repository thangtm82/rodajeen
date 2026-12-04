using Rodaje.App.Localization;
using Rodaje.Export;
using Rodaje.Media.Export;

namespace Rodaje.App.Views.Export;

/// <summary>Labels for the existing export choices; never used as settings keys or encoder arguments.</summary>
internal static class ExportAdvancedText
{
    private const string Prefix = "Export.Advanced.";

    internal static string Get(UiText text, string key) => text.Get(Prefix + key);

    internal static string Format(UiText text, string key, params object[] arguments) => text.Format(Prefix + key, arguments);

    internal static string Container(UiText text, ExportContainer value) => value == ExportContainer.ImageSequence
        ? ExportDialogText.Get(text, "Summary.ImageSequence")
        : text.GetOr(Prefix + "Container." + value, ExportChoices.ContainerName(value));

    internal static string Codec(UiText text, ExportCodec value) => text.GetOr(Prefix + "Codec." + value, ExportChoices.CodecName(value));

    internal static string Rate(UiText text, RateChoice value) => Get(text, "Rate." + value);

    internal static string Fit(UiText text, ExportFit value) => Get(text, "Fit." + value);

    internal static string Subtitle(UiText text, SubtitleExport mode) => Get(text, "Subtitle." + mode);

    internal static string Encoder(UiText text, EncoderSpec encoder)
    {
        string where = encoder.Vendor switch
        {
            EncoderVendor.Nvidia or EncoderVendor.Amd or EncoderVendor.Intel or EncoderVendor.Microsoft => Get(text, "Vendor." + encoder.Vendor),
            _ => Get(text, "Vendor.Software"),
        };
        string label = Format(text, "Encoder", where, encoder.Id);
        if (encoder.Note is not { Length: > 0 } note)
        {
            return label;
        }

        // Localize the built-in note only; preserve modified/custom diagnostic prose.
        string detail = ExportEncoderCatalog.Find(encoder.Id)?.Note == note ? text.GetOr(Prefix + "EncoderNote." + encoder.Id, note) : note;
        return Format(text, "Encoder.Detail", label, detail);
    }
}
