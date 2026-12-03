using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Rodaje.App.Views.Inspector.Properties;

internal sealed partial class PropertiesPanel
{
    private string TransformText(string key) => _text.Get("Inspector.Transform." + key);

    private void ApplyTransformText()
    {
        NameAndTip(MoreButton, "More", "More.Tip");
        ResetAllItem.Text = TransformText("ResetAll");
        Tip(ResetAllItem, "ResetAll.Tip");
        SavePresetItem.Text = TransformText("SavePreset");
        Tip(SavePresetItem, "SavePreset.Tip");
        TransformNote.Text = TransformText("Disabled");
        PlayheadNote.Text = TransformText("OutsideClip");

        PlacementSection.Title = TransformText("Placement");
        NameAndTip(PlacementReset, "Placement.Reset", "Placement.Reset.Tip");
        FlipLabel.Text = TransformText("Flip");
        Tip(FlipLabel, "Flip.Tip");
        FlipXLabel.Text = TransformText("Horizontal");
        FlipYLabel.Text = TransformText("Vertical");
        NameAndTip(FlipXButton, "Flip.X");
        NameAndTip(FlipYButton, "Flip.Y");

        ShapeSection.Title = TransformText("Shape");
        NameAndTip(ShapeReset, "Shape.Reset");
        ShapeNote.Text = TransformText("Shape.Note");

        OpacitySection.Title = TransformText("Opacity");
        Tip(HdrRow, "Hdr.Tip");
        HdrNote.Text = TransformText("Hdr.Note");
        HdrExpandLabel.Text = TransformText("Hdr.ExpandShort");
        Tip(HdrExpandLabel, "Hdr.Expand");
        NameAndTip(HdrExpandSwitch, "Hdr.Expand", "Hdr.Expand.Tip");
        BlendLabel.Text = TransformText("Blend");
        Tip(BlendLabel, "Blend.Mode");
        NameAndTip(BlendBox, "Blend.Mode", "Blend.Tip");

        MotionBlurSection.Title = TransformText("MotionBlur");
        MotionBlurLabel.Text = TransformText("Enabled");
        NameAndTip(MotionBlurSwitch, "MotionBlur", "MotionBlur.Tip");
        MotionBlurNote.Text = TransformText("MotionBlur.Note");
        HdrExpandSwitch.OnContent = MotionBlurSwitch.OnContent = TransformText("On");
        HdrExpandSwitch.OffContent = MotionBlurSwitch.OffContent = TransformText("Off");

        GraphSection.Title = _text.Get("Shell.Menu.Action.inspector:Graph");
        NameAndTip(GraphParameterBox, "Graph.Parameter", "Graph.Parameter.Tip");
        GraphValueButton.Content = TransformText("Graph.Value");
        GraphSpeedButton.Content = _text.Get("Shell.Menu.Action.inspector:Speed");
        Tip(GraphValueButton, "Graph.Value.Tip");
        Tip(GraphSpeedButton, "Graph.Speed.Tip");
    }

    private string AudioText(string key) => _text.Get("Inspector.Audio." + key);

    private void ApplyAudioText()
    {
        AudioSection.Title = AudioText("Title");
        AudioNameAndTip(AudioReset, "Reset", "Reset.Tip");
        LoudnessLabel.Text = AudioText("Loudness");
        ToolTipService.SetToolTip(LoudnessLabel, AudioText("Loudness.Tip"));
        NormalizeButton.Content = AudioText("Normalize");
        AudioNameAndTip(NormalizeButton, "Normalize.Name", "Normalize.Tip");
        PresetLabel.Text = AudioText("Preset");
        ToolTipService.SetToolTip(PresetLabel, AudioText("Preset.LabelTip"));
        AudioNameAndTip(PresetBox, "Preset.Name", "Preset.Tip");
        FadesLabel.Text = AudioText("Fades");
        FadeShapeLabel.Text = AudioText("Curve");
        ToolTipService.SetToolTip(FadeShapeLabel, AudioText("Curve.LabelTip"));
        AudioNameAndTip(FadeShapeBox, "Curve.Name", "Curve.Tip");
    }

    private void AudioNameAndTip(FrameworkElement element, string name, string tip)
    {
        AutomationProperties.SetName(element, AudioText(name));
        ToolTipService.SetToolTip(element, AudioText(tip));
    }

    private void Tip(FrameworkElement element, string key) => ToolTipService.SetToolTip(element, TransformText(key));

    private void NameAndTip(FrameworkElement element, string key, string? tip = null)
    {
        AutomationProperties.SetName(element, TransformText(key));
        Tip(element, tip ?? key);
    }
}
