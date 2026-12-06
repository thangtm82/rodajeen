using Rodaje.App.Localization;
using Rodaje.App.Services.Inspector;
using Rodaje.Audio.Metering;

namespace Rodaje.App.Services.Audio;

/// <summary>Formats meter readings without changing their numeric inputs or allocating readout strings during playback.</summary>
internal sealed class MeterDisplayText
{
    private const int SilenceIndex = 731;
    private readonly UiText _ui;
    private readonly string[] _readouts = new string[SilenceIndex + 1];
    private readonly string[] _integratedReadouts = new string[SilenceIndex + 1];

    internal MeterDisplayText(UiText ui)
    {
        _ui = ui;
        for (int i = 0; i < SilenceIndex; i++)
        {
            double value = Math.Round(3 - (i / 10.0), 1);
            string number = value.ToString("0.0", ui.NumberFormat).Replace('-', '−');
            _readouts[i] = value > 0 ? "+" + number : number;
        }

        _readouts[SilenceIndex] = "−∞";
        for (int i = 0; i < _readouts.Length; i++)
        {
            _integratedReadouts[i] = "I " + _readouts[i];
        }
    }

    // 0 maps to +3.0, 730 to −70.0 (when rounding above the floor), and 731 to silence.
    internal static int ReadoutIndex(double decibels) =>
        decibels <= MeterBallistics.FloorDecibels || double.IsNaN(decibels)
            ? SilenceIndex
            : (int)Math.Round((3 - Math.Min(decibels, 3)) * 10);

    internal string Readout(int index) => _readouts[index];

    internal string Readout(double decibels) => _readouts[ReadoutIndex(decibels)];

    internal string Integrated(double decibels) => _integratedReadouts[ReadoutIndex(decibels)];

    internal string LoudnessTip(double momentary, double shortTerm, double integrated, double master) =>
        _ui.Format("Meters.LoudnessTip", Readout(momentary), Readout(shortTerm), Readout(integrated), Signed(_ui, master));

    internal string MasterGainItem(double master) => master == 0
        ? _ui.Get("Meters.NoMasterGain")
        : _ui.Format("Meters.ClearMasterGain", Signed(_ui, master));

    internal static string Signed(UiText ui, double db) => (db > 0 ? "+" : "") + InspectorParameterText.Number(ui, db);

    internal static string NormalizedMix(UiText ui, double measured, double gain, bool limited, double peakLimit) =>
        limited
            ? ui.Format("Meters.MixNormalized.Limited", InspectorParameterText.Number(ui, measured), Signed(ui, gain),
                InspectorParameterText.Number(ui, peakLimit))
            : ui.Format("Meters.MixNormalized.Body", InspectorParameterText.Number(ui, measured), Signed(ui, gain));
}
