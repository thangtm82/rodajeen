using Rodaje.App.Localization;
using Rodaje.App.Services.Inspector;
using Rodaje.Core.Commands;
using Rodaje.Core.Editing;
using Rodaje.Core.Effects;
using Rodaje.Core.Model;
using Rodaje.Core.Serialization;
using Rodaje.Core.Timing;
using O = Rodaje.Core.Model.BuiltInEffects.MaskOptions;

namespace Rodaje.App.Tests.Inspector;

public sealed class MaskLocalizationTests
{
    [Theory]
    [InlineData("en", "2 masks", "Mask 2", "Subtract", "Ellipse", "A missing effect", "1.75")]
    [InlineData("es", "2 máscaras", "Máscara 2", "Restar", "Elipse", "Un efecto que ya no está", "1,75")]
    public void LocalizedLabelsDoNotChangeTargetValues(
        string locale, string count, string unnamed, string mode, string shape, string missing, string decimalWeight)
    {
        var text = new UiText(locale);
        var clip = new Clip { Id = "clip", MediaId = "media" };
        clip.Effects.Add(new EffectInstance { Id = "effect", Type = BuiltInEffects.Color, Enabled = false });
        var mask = new EffectInstance { Id = "mask", Type = BuiltInEffects.Mask };
        clip.Effects.Add(mask);

        Assert.Equal(count, MaskText.Count(text, 2));
        Assert.Equal(unnamed, MaskText.DisplayName(text, mask, 2));
        Assert.Equal(mode, MaskText.Mode(text, "subtract"));
        Assert.Equal(shape, MaskText.Shape(text, "ellipse"));
        Assert.Equal(decimalWeight, MaskText.Weight(text, 1.75));
        foreach (string value in EffectRegistry.MaskModes)
        {
            Assert.Equal(text.Raw("Inspector.Masks.Mode." + value), MaskText.Mode(text, value));
        }

        foreach (string value in EffectRegistry.MaskShapes)
        {
            Assert.Equal(text.Raw("Inspector.Masks.Shape." + value), MaskText.Shape(text, value));
        }

        Assert.Equal(0, MaskTargetChoices.Build(text, clip, mask).Selected);
        mask.Options[O.Use] = "effects";
        Assert.Equal(1, MaskTargetChoices.Build(text, clip, mask).Selected);
        mask.Options[O.Target] = "effect";
        Assert.Equal(2, MaskTargetChoices.Build(text, clip, mask).Selected);
        mask.Options[O.Target] = "hiệu ứng {cũ}";
        (ChoiceList<string> list, int selected) = MaskTargetChoices.Build(text, clip, mask);
        Assert.Equal(missing, list.Labels[selected]);
        Assert.Equal(3, selected);
        Assert.True(list.TryGet(selected, out string valueAtSelection));
        Assert.Equal("hiệu ứng {cũ}", valueAtSelection);
    }

    [Fact]
    public void RenderingLocalizedNamesLeavesSavedNameShapeKeysAndTargetUntouched()
    {
        var project = ProjectFactory.CreateDefault("Đà Nẵng", new SequentialIdGenerator());
        Sequence sequence = project.Sequences[0];
        Time end = Time.FromFrames(60, Rational.Fps30);
        project.Media.Add(new MediaRef { Id = "media", Name = "Mặt nạ.mp4", Duration = end, HasVideo = true });
        var clip = new Clip { Id = "clip", MediaId = "media", SourceOut = end };
        sequence.VideoTracks[0].Clips.Add(clip);
        var undo = new UndoStack(project);
        var zone = Edits.AddMaskedZone(sequence.Id, clip.Id, ZoneEffect.Blur);
        undo.Execute(zone);
        string maskId = zone.CreatedIds[1];
        Time key = Time.FromFrames(10, Rational.Fps30);
        undo.Execute(Edits.ConvertMaskToBezier(sequence.Id, clip.Id, maskId, Time.Zero, 16.0 / 9));
        undo.Execute(Edits.SetMaskShapeKey(sequence.Id, clip.Id, maskId, key));
        undo.Execute(Edits.SetEffectOption(sequence.Id, clip.Id, maskId, O.Name, "Mặt nạ {giữ nguyên}"));
        EffectInstance mask = clip.Effects.Single(e => e.Id == maskId);
        string before = ProjectSerializer.Serialize(project);

        foreach (string locale in new[] { "en", "es" })
        {
            var text = new UiText(locale);
            string name = MaskText.DisplayName(text, mask, 1);
            Assert.Equal("Mặt nạ {giữ nguyên}", name);
            Assert.Contains(name, MaskText.Format(text, "Hide.Name", name), StringComparison.Ordinal);
            Assert.Contains(text.Raw("Inspector.Masks.Note.Animated"),
                MaskText.Note(text, mask, MaskShape.Bezier, "đích {A}"), StringComparison.Ordinal);
            Assert.Equal(2, MaskTargetChoices.Build(text, clip, mask).Selected);
        }

        Assert.Equal(before, ProjectSerializer.Serialize(project));
        EffectInstance reopened = ProjectSerializer.Deserialize(before).Sequences[0].GetClip(clip.Id).Clip.Effects.Single(e => e.Id == maskId);
        Assert.Equal(zone.CreatedIds[0], reopened.Options[O.Target]);
        Assert.Equal("Mặt nạ {giữ nguyên}", reopened.Options[O.Name]);
        Assert.Equal(key, MaskShapeTrack.Parse(reopened.Options[O.ShapeKeys])!.TimeAt(0));
    }
}
