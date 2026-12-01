using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Rodaje.App.Diagnostics;
using Rodaje.App.Views.Inspector;
using Windows.Globalization.NumberFormatting;

namespace Rodaje.App.Localization;

public sealed partial class LocalizationProbeView : UserControl
{
    private readonly ProbeText _text;
    private const int SampleCount = 3;
    private const double SampleSpeed = 1.5;

    internal LocalizationProbeView(string? requestedLanguage)
    {
        _text = new ProbeText(requestedLanguage);
        InitializeComponent();
        ProbeMessage.Text = _text.ClipCount(SampleCount);
        ProbeNumber.NumberFormatter = new TypedNumberFormatter(1, _text.NumberFormat);
        ProbeNumber.Value = SampleSpeed;
    }

    public string ProbeLabelText => _text.Get("label");

    public string ProbeNumberName => _text.Get("accessibleName");

    internal void Verify(Metrics metrics)
    {
        string numberName = AutomationProperties.GetName(ProbeNumber);
        string expectedNumber = _text.Language == "en" ? "1.5" : "1,5";
        if (!IsLoaded || !string.Equals(ProbeLabel.Text, ProbeLabelText, StringComparison.Ordinal)
            || !string.Equals(numberName, ProbeNumberName, StringComparison.Ordinal)
            || !string.Equals(ProbeMessage.Text, _text.ClipCount(SampleCount), StringComparison.Ordinal)
            || !string.Equals(ProbeNumber.Text, expectedNumber, StringComparison.Ordinal)
            || ProbeNumber.Value != SampleSpeed || ProbeNumber.NumberFormatter is not INumberParser parser
            || parser.ParseDouble("1.5") != SampleSpeed || parser.ParseDouble("1,5") != SampleSpeed
            || parser.ParseDouble("1.000") != 1 || parser.ParseDouble("1.000,5") is not null)
        {
            throw new InvalidOperationException("Localization probe did not bind or format the live controls as expected.");
        }

        metrics.Note("i18n-probe: locale=" + _text.Language);
        metrics.Note("i18n-probe: label=" + ProbeLabel.Text);
        metrics.Note("i18n-probe: message=" + ProbeMessage.Text);
        metrics.Note("i18n-probe: accessibility=" + numberName);
        metrics.Note("i18n-probe: number=" + ProbeNumber.Text);
        metrics.Note("i18n-probe: fallback=" + _text.Get("fallback"));
    }
}
